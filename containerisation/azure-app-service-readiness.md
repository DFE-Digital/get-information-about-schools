# Azure App Service Containerisation Readiness

**Assessment date:** 2026-12-02
**Scope:** Repository contents, with particular focus on the deployable `Web/Edubase.Web.UI` application. This is a source review, not a live-environment inspection or load test.

## Executive summary

The deployable service in this repository is a **classic ASP.NET MVC 5 / Web API 2 application targeting .NET Framework 4.8**. It is hosted by IIS and is not portable to a Linux container without a substantial framework migration. The supported near-term container target is therefore a **Windows Server Core container on an Azure App Service Windows custom-container plan**, using the .NET Framework ASP.NET image. Microsoft currently documents the .NET Framework 4.8.1 / Windows Server Core LTSC 2022 image as an App Service-cached parent image; a Linux App Service container is not appropriate for this application.

The application is technically packageable, but it is **not ready for production container rollout**. The highest-risk gaps are:

1. Checked-in runtime defaults select the sign-in simulator and contain staging/localhost SAML values. The Release transform does not replace these values. Confirm the effective production settings before any image is built or released.
2. There is no dedicated unauthenticated health endpoint. The only inspected SQL status route is authenticated and checks only SQL.
3. The current pipeline emits and deploys a Web Deploy ZIP to a Windows Web App; it does not produce a filesystem-published container artifact or build/push an image.
4. Container builds require a Windows container build host and Windows App Service plan. They cannot be validated with a normal Linux Docker builder or from this macOS workspace.
5. A static Digest nonce salt is checked into `Web.config`; remove and rotate it before publishing an image. Runtime credentials are expected to be configured outside the source tree, but those deployed values were not available for inspection.

**Readiness score: 4/10.** The app already targets .NET Framework 4.8, is built on Windows, and is currently deployed to Windows App Service, so the runtime model is compatible with a Windows container. However, the production configuration, health contract, image build/publish path, and Windows-container CI capability are not demonstrated, and the health and authentication settings must be made deployment-safe first.

## 1. Application discovery

### Type and entry points

- **Primary app:** C# ASP.NET MVC 5 and ASP.NET Web API 2, targeting .NET Framework `v4.8`; the web project builds as a library, not a self-hosting executable. See [`Edubase.Web.UI.csproj`](../Web/Edubase.Web.UI/Edubase.Web.UI.csproj#L13) and its target framework at [line 17](../Web/Edubase.Web.UI/Edubase.Web.UI.csproj#L17).
- **Host/entry point:** IIS loads `Global.asax`, whose `MvcApplication.Application_Start` configures Web API, dependency injection, filters, routes, cache initialization, logging, and lookup services. See [`Global.asax`](../Web/Edubase.Web.UI/Global.asax) and [`Global.asax.cs`](../Web/Edubase.Web.UI/Global.asax.cs#L31).
- **Authentication startup:** OWIN startup is selected by `owin:appStartup` in `Web.config`. Both `StartupSASimulator` and `StartupSecureAccess` exist; the checked-in value selects `SASimulatorConfiguration` ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L371), [`StartupSASimulator.cs`](../Web/Edubase.Web.UI/App_Start/StartupSASimulator.cs#L18), [`StartupSecureAccess.cs`](../Web/Edubase.Web.UI/App_Start/StartupSecureAccess.cs#L19)).
- **Build-only front end:** JavaScript/CSS assets use Node/npm and webpack. This is a build step, not a separate runtime service: [`package.json`](../Web/Edubase.Web.UI/package.json) defines `buildCi`; the pipeline runs `npm ci` and then that build ([`template-build-and-test.yml`](../pipelines/template-build-and-test.yml#L104)).
- **Other projects:** The solution includes shared .NET libraries, tests, and a .NET 10 acceptance-test project. They are not separate runtime processes for the web app. Repository architecture documentation describes the Java API as a separate backend system; Java backend source is not part of this Web UI image scope ([container diagram](../documentation/service/container.md)).

### Build, configuration, and run today

The Azure pipeline restores and builds the solution with Visual Studio/MSBuild, precompiles/packages the web application, and publishes `Edubase.Web.UI.zip` ([`template-build-and-test.yml`](../pipelines/template-build-and-test.yml#L125)). Deployment retrieves secrets from Azure Key Vault in the pipeline and uses `AzureRmWebAppDeployment@4` with `appType: webApp` and Web Deploy; the comment explicitly calls out Windows App Service because of .NET Framework ([`template-deployment-stage.yml`](../pipelines/template-deployment-stage.yml#L73), [lines 102–121](../pipelines/template-deployment-stage.yml#L102)).

The web process runs inside IIS. The image must therefore supply IIS and the .NET Framework ASP.NET runtime. Do not attempt to run the existing assembly directly with `dotnet`, Kestrel, or a Linux base image.

### Background work

- `Application_Start` initializes cache and schedules Azure Table Logger flush and purge operations in the web process ([`Global.asax.cs`](../Web/Edubase.Web.UI/Global.asax.cs#L63)). These are timer-like activities, not a separately deployed worker. They will be instantiated per IIS application instance; verify multi-instance effects and ensure App Service `Always On`/startup behavior is understood.
- [`webjobs-list.json`](../Web/Edubase.Web.UI/Properties/webjobs-list.json#L3) refers to `../Edubase.Indexer/Edubase.Indexer.csproj`, but that project is not present in the tracked tree or solution. Treat this as a stale/unresolved WebJob declaration until its owner confirms whether an indexer must be deployed separately.
- No active queue consumer, scheduled-job framework, service/daemon executable, or interactive process was found in the Web UI runtime code. `Web/Application Integration EndPoints.txt` lists Service Bus and Azure Search, and `Edubase.Services/App.config` contains a placeholder Service Bus connection string, but this did not establish active use by this web app. Verify with the owners before adding infrastructure.

## 2. Dependencies

### Runtime and build dependencies

| Dependency | Role | Container or external? |
|---|---|---|
| Windows Server Core LTSC 2022, IIS, ASP.NET/.NET Framework 4.8.1 runtime | Hosts the .NET Framework 4.8 application. .NET Framework 4.8.1 is an in-place compatible runtime for a 4.8-targeted app; validate the real application on the selected image. | **Inside the runtime image.** |
| `Edubase.Web.UI`, `Edubase.Common`, `Edubase.Data`, `Edubase.Services`, `Edubase.Services.Texuna`, compiled assemblies and published static content | Application code and its internal project references. | **Inside the image.** |
| Node.js/npm, webpack, Vue and frontend packages | Build-time asset compilation; pipeline already runs `npm ci` and `npm run buildCi`. | **Build agent only**, not the runtime image. |
| .NET Framework NuGet dependencies | Pinned in `packages.config` and classic project references. Principal runtime families include ASP.NET MVC/Web API/Razor, OWIN, Sustainsys.Saml2, Autofac, Entity Framework 6, `Microsoft.Data.SqlClient`, Azure Storage, StackExchange.Redis, Application Insights, Newtonsoft.Json, CsvHelper, OpenXML, and Polly/CompaniesHouse. | **Assemblies in the published site**; NuGet cache and test packages stay out of the runtime image. |

The package manifests are the authoritative complete pinned inventory: [`Web/Edubase.Web.UI/packages.config`](../Web/Edubase.Web.UI/packages.config), [`Edubase.Common/packages.config`](../Web/Edubase.Common/packages.config), [`Edubase.Data/packages.config`](../Web/Edubase.Data/packages.config), [`Edubase.Services/packages.config`](../Web/Edubase.Services/packages.config), and [`Edubase.Services.Texuna/packages.config`](../Web/Edubase.Services.Texuna/packages.config). Example direct versions include MVC 5.3.0, OWIN 4.2.2, Sustainsys.Saml2 2.10.0, Azure Storage 9.3.3, Redis 2.1.28, and Application Insights 2.22.0. Preserve the existing restore/build process initially; package modernization is a separate change.

### External infrastructure and services

| Dependency | Evidence / usage | Classification |
|---|---|---|
| Azure Storage account: Azure Table Storage and Blob Storage | `DataConnectionString` is parsed at startup and used by table repositories, logging, and `BlobService`; the connection string is blank in the checked-in default config ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L22), [`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L99), [`BlobService.cs`](../Web/Edubase.Services/BlobService.cs)). | **External; required for current application features and startup paths.** |
| GIAS backend REST APIs (main/Texuna, Lookup, Governor Search) | Base URLs and Basic-auth usernames/passwords are configuration keys; clients are registered in `IocConfig` ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L210), [`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L164)). Core reads, writes, search and downloads rely on these APIs. | **External; core application dependency.** |
| SQL Server | `FrontEndDatabase` is the SQL connection string; migration feature flags default to `false` in checked-in config, while SQL-backed repositories and an authenticated `/api/sql` action exist ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L42), [`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L461), [`SqlDataController.cs`](../Web/Edubase.Web.UI/Controllers/Api/SqlDataController.cs#L13)). | **External; required only where SQL-backed features/migrations are enabled.** |
| Redis | `Redis` connection string; `CacheConfig` enables central caching except for `localdev`, and cache code also supports in-memory storage ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L33), [`CacheConfig.cs`](../Web/Edubase.Common/Cache/CacheConfig.cs#L37)). | **External, optional/operationally important; do not make a container-local Redis.** |
| DfE Sign-in / SAML identity provider | SAML metadata and callback are settings; startup uses OWIN cookie authentication and SAML ([`StartupSecureAccess.cs`](../Web/Edubase.Web.UI/App_Start/StartupSecureAccess.cs#L25), [`Web.config`](../Web/Edubase.Web.UI/Web.config#L386)). | **External; required for authenticated production flows.** |
| Companies House | Service/client plus configured base URL and API key ([`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L214), [`Web.config`](../Web/Edubase.Web.UI/Web.config#L224)). | **External third-party API; feature-specific.** |
| Schools Financial Benchmarking, Compare School Performance, Ofsted | Configured client URLs/timeouts and optional credentials in `Web.config`; corresponding clients are registered in `IocConfig` ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L245), [line 271](../Web/Edubase.Web.UI/Web.config#L271), [line 289](../Web/Edubase.Web.UI/Web.config#L289), [`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L271)). | **External third-party/service APIs; optional or feature-specific, but required for their corresponding features.** |
| Azure Maps and Ordnance Survey Places | HTTP clients use configured service URLs and API-key settings ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L329), [`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L427)). | **External APIs; feature-specific.** |
| Application Insights / Azure trace logging | Application Insights web modules are configured and packages are included; Azure Table Logger uses the storage connection string ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L438), [`Global.asax.cs`](../Web/Edubase.Web.UI/Global.asax.cs#L70)). | **External telemetry/storage; operationally recommended, not an image dependency.** |
| SMTP | DI registers `MockSmtpEndPoint`, with a comment stating email reporting is not currently needed ([`IocConfig.cs`](../Web/Edubase.Web.UI/App_Start/IocConfig.cs#L95)). | **No live SMTP dependency evidenced for this app.** |

No runtime dependency should be installed as a host service inside the application container. SQL, Redis, Storage, identity, and APIs remain independently operated infrastructure.

## 3. Configuration analysis

### Current sources

1. `Web/Edubase.Web.UI/Web.config` is the principal runtime source for connection strings and app settings. It contains connection-string slots for `DataConnectionString`, `Redis`, and `FrontEndDatabase`; all three are empty in the checked-in default file.
2. `Web.Debug.config` and `Web.Release.config` are XML transforms. Release removes the `debug` attribute and disables Glimpse/inserts HTTPS rewrite behavior, but it does not correct the SAML simulator, staging metadata, localhost callback, `Environment=dev`, or the checked-in Digest nonce salt ([`Web.Release.config`](../Web/Edubase.Web.UI/Web.Release.config#L1)).
3. The deployment template retrieves Key Vault values during the pipeline. That proves CI/CD has a Key Vault step, **not** that the running container queries Key Vault or that all runtime settings are wired from it ([`template-deployment-stage.yml`](../pipelines/template-deployment-stage.yml#L73)).
4. Under `DEBUG`, `Application_Start` reads an ignored local secrets XML file and mutates `ConfigurationManager` values. That is a developer-only path; publish Release builds and never copy local secrets into the build context ([`Global.asax.cs`](../Web/Edubase.Web.UI/Global.asax.cs#L31)).
5. A source scan found no direct `Environment.GetEnvironmentVariable` or command-line argument configuration use in the web runtime. Configuration is read through `ConfigurationManager.AppSettings` and `.ConnectionStrings`; environment-driven overrides must be explicitly tested rather than assumed.

### Values to externalise and verify

- **Immediate production check:** `owin:appStartup` currently selects `SASimulatorConfiguration`; the default `ApplicationIdpEntityId` is a staging URL, metadata points to a pre-production host, and the callback points to localhost ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L371), [lines 386–388](../Web/Edubase.Web.UI/Web.config#L386)). The Release transform does not replace them. Verify the effective App Service settings and force `SecureAccessConfiguration` plus the correct production entity ID, public origin, callback, and metadata before image release.
- `Environment=dev`, API base URLs, Companies House beta URL, Ofsted's HTTP URL, feature flags, external API credentials, storage connection strings, SQL connection strings, Redis connection string, telemetry keys, and all public origin/forwarded-host settings must be environment-specific. The Ofsted URL uses HTTP in the checked-in file; confirm a supported HTTPS endpoint.
- `DigestNonceSalt` is a literal in the checked-in `Web.config` HTTP auth section ([line 774](../Web/Edubase.Web.UI/Web.config#L774)). Remove it from source/image config, rotate the value if used, and inject it securely. Other credential fields in the default `Web.config` are empty; default API usernames are non-secret identifiers. A sample Service Bus value in `Edubase.Services/App.config` is a placeholder, not evidence of a live secret.

### Twelve-factor recommendation

- Keep one immutable image per commit. Use App Service application settings / connection strings for non-secret environment-specific values; do not rebuild an image to change a URL or feature flag.
- Add a typed configuration adapter that reads environment-provided values and validates required settings at startup. Existing `ConfigurationManager` access does not itself establish that direct environment overrides work.
- Use App Service Key Vault references backed by a system-assigned or user-assigned managed identity for secret values. Keep values out of Docker `ARG`, `ENV`, build logs, image layers, and repository transforms. Migrate Storage and other Azure clients toward managed identity where supported rather than long-lived account keys.
- Fail startup explicitly for missing required production config (main API, Storage, identity settings); allow explicitly optional integrations to be disabled with clear diagnostics.
- Keep all environment-specific SAML, backend URLs, feature flags, timeout/retry settings, logging/telemetry configuration, forwarded-host allowlists, and storage/network endpoint settings documented as a deployment contract.

## 4. Container readiness and blockers

### Findings

- **Windows-only runtime:** `System.Web`, `Global.asax`, IIS web application targets, and .NET Framework 4.8 require Windows. A Linux container is a blocker unless the app is ported to modern .NET/ASP.NET Core.
- **Local temp files:** bulk upload controllers save requests using `FileHelper.GetTempFileName`, which uses `Path.GetTempPath()`; one path deletes the file only after the backend call ([`FileHelper.cs`](../Web/Edubase.Common/IO/FileHelper.cs#L298), [`BulkUpdateController.cs`](../Web/Edubase.Web.UI/Areas/Establishments/Controllers/BulkUpdateController.cs#L38)). The checked-in `httpRuntime` and IIS request filters permit requests up to approximately 100 MB ([`Web.config`](../Web/Edubase.Web.UI/Web.config#L429), [line 713](../Web/Edubase.Web.UI/Web.config#L713)). Temp storage is ephemeral and finite: set a private writable temp directory, quota/monitor it, and ensure cleanup occurs on every failure path. Do not use it as durable storage.
- **In-memory state/cache:** the cache has an in-memory mode and distributed Redis mode. IIS recycle, container replacement, and scale-out discard local memory. Confirm session/cookie behavior across restarts/instances; ensure the ASP.NET machine key / OWIN cookie protection is stable across instances if authentication cookies must survive routing between them.
- **Application background timers:** logger flush/purge runs inside IIS worker lifecycle. Ensure repeated app starts/scale-out do not produce unwanted duplicate scheduled operations. Move durable/critical scheduled work to an independent worker if discovered.
- **No shared network-drive dependency or persistent local application data was found** in the inspected runtime paths. Local setup creates developer-only SAML material and Azurite data under the developer profile; these are not production state and must not enter the image ([`LocalSetup.ps1`](../Web/LocalSetup.ps1), [`StartLocalServices.ps1`](../Web/StartLocalServices.ps1)).
- **No interactive/daemon runtime process** was found. IIS is the required process supervisor inside the Windows ASP.NET base image.
- **Logs:** configured log4net appender is an Azure trace appender, not a local log file ([`log4net.config`](../Web/Edubase.Web.UI/log4net.config)). Retain platform/centralized logging and avoid relying on local container files.
- **Health checks:** no general liveness/readiness route was found. `/api/sql` is `[Authorize]` and tests only SQL; it is not a suitable probe for an app that may not require SQL ([`SqlDataController.cs`](../Web/Edubase.Web.UI/Controllers/Api/SqlDataController.cs#L13)).

### Explicit blockers before production containerisation

1. Confirm production SAML settings and effective App Service overrides; remove simulator/staging/localhost defaults from the production artifact.
2. Remove/rotate the checked-in Digest nonce salt and prove secret/config values are not in the published site or image layers.
3. Implement an anonymous, low-cost health contract. Add `/health/live` (process only), `/health/ready` (critical startup dependencies), and optionally `/health/startup`; ensure the HTTP auth module and App Service routing permit the platform probe. The routes do not exist today.
4. Add a Windows Server 2022 container build/release agent or otherwise demonstrate a supported Windows-container build path; add image push to ACR and custom-container App Service configuration.
5. Change the build output from Web Deploy-only ZIP to a verified filesystem-published site folder for the Docker context. Confirm Release transforms, static assets, precompiled views, `Web.config`, and required native/runtime DLLs are present.
6. Resolve whether the undeclared `Edubase.Indexer` WebJob is stale or a required separate deployment.
7. Test restart, scale-out, authentication cookies, cache invalidation, temp-file cleanup and external dependency failover on the actual Windows base image.

These are operational/configuration and platform gaps; they do not mean the assembly cannot be run in a Windows container.

## 5. Build process and image contents

### Recommended build flow

1. Keep the known pipeline steps initially: `npm ci`; `npm run buildCi`; Windows MSBuild restore; Release build and precompile. The existing pipeline already executes these steps and packages a Web Deploy archive.
2. Add a filesystem publish output for the Web UI (in addition to, or instead of, the ZIP) and verify it by deploying that exact folder to a disposable Windows IIS instance.
3. Pass only that clean published directory as the Docker build context. Build and push the Windows image from a Windows container-capable CI agent. The proposed Dockerfile below deliberately consumes `containerisation/publish/`; it does not attempt to reinstall Node or duplicate the proven CI asset build.
4. Use the .NET Framework ASP.NET runtime image as the final stage. Do not copy source, tests, NuGet caches, `node_modules`, SDK/build tools, local secrets, or the Web Deploy package into the runtime layer.

This keeps compiler/toolchain dependencies outside the final image and avoids an unverified Node installation inside the legacy .NET Framework SDK image. The Dockerfile is a two-stage **published-artifact staging + runtime** build. Compilation still happens in the existing Windows build pipeline.

### Size and hygiene

- Build only the web UI and its project references; do not include unit/acceptance test outputs in `publish/`.
- Use `npm ci`, not `npm install`; retain lockfiles for reproducibility.
- Publish Release/precompiled output and static assets only. Confirm whether `.cshtml` files are needed at runtime before excluding any content.
- Exclude source, `.git`, documentation, logs, test results, `bin/obj`, package caches, `node_modules`, local config and certificate files from the Docker context.
- Use a supported LTSC Windows base. Scan images, rebuild regularly for Windows base-image security updates, and pin the verified production digest in the release process. Windows Server 2025 base images are not currently documented as supported by App Service.

## 6. Runtime sizing and health

No production traffic profile, load test, or current memory/CPU telemetry was available. Treat these numbers as a **starting test envelope**, not a capacity guarantee:

| Runtime | Initial sizing proposal | Notes |
|---|---|---|
| Azure App Service Windows custom container | Start with a production-appropriate Windows App Service plan sized to provide roughly 1 vCPU and 2 GiB memory per worker; test with expected concurrency and bulk/download traffic. Scale out only after verifying auth cookies and shared state. | App Service plans are sized at the plan/worker level, not with per-container Kubernetes requests. |
| Kubernetes, if selected instead | Windows node pool on matching LTSC 2022; pod request `cpu: 1000m`, `memory: 2Gi`; initial limits `cpu: "2"`, `memory: 4Gi`. | Advisory only. Windows containers cannot schedule to Linux nodes. Load-test and tune. |
| Writable storage | Ephemeral writable temp only; reserve at least 1 GiB per instance as a starting floor and measure concurrent upload/temp use. | No persistent local application data. Store durable content in Blob Storage. |

The app allows large HTTP requests and includes large download/bulk workflows, so capture peak working set and temp use during realistic concurrency tests. App Service built-in health checks should use `/health/ready` after it is implemented. For Kubernetes, use:

- **Liveness:** `/health/live`, no remote dependency checks, to avoid restart storms during an upstream outage.
- **Readiness:** `/health/ready`, 200 only after application initialization and required local/critical dependencies are usable.
- **Startup:** `/health/startup`, 200 only after `Application_Start` initialization completes; configure generous initial delay/failure threshold for IIS startup and cache initialization.

No existing endpoint can safely fill these roles as-is. `/api/sql` requires authorization and is only a database test.

## 7. Security

- **Credentials:** checked-in connection string and password/API-key slots in `Web.config` are blank. This does not prove that deployed App Service settings are empty; those were not inspectable. Do not copy live settings into the build.
- **Hardcoded sensitive configuration:** a Digest nonce salt is present in `Web.config`; remove it from source and image, rotate if live, and source it from Key Vault. `Edubase.Services/App.config` contains an obvious Service Bus placeholder, not a usable credential.
- **SAML:** local setup creates a self-signed signing certificate for developer/test use and writes an ignored PFX at repository root; the production image must not contain it. Production identity metadata, callback, entity ID, and public origin must be externalized and tested.
- **Least privilege:** Windows IIS images do not use the Linux `USER` model in the same way. Keep IIS/App Pool worker execution under its least-privileged application-pool identity; make published application content read-only and grant write access only to the dedicated temp directory. Do not grant the whole site write access.
- **Image hardening:** use Microsoft-supported patched LTSC images, scan the final image and dependencies, sign/attest the image, pin the production digest, use ACR managed identity for image pulls, and rebuild on base-image updates. Keep debug tooling such as Glimpse disabled; verify Release transforms.
- **Secret integration:** the existing Azure Key Vault task is a pipeline-time retrieval step. Prefer App Service Key Vault references with managed identity for runtime configuration; do not put secrets in `Dockerfile ARG`/`ENV`, image labels, or build logs.
- **SAML algorithm:** `StartupSecureAccess` configures a SHA-1 minimum incoming signing algorithm. Confirm IdP compatibility and upgrade the accepted signature policy as a separate security change before rollout ([`StartupSecureAccess.cs`](../Web/Edubase.Web.UI/App_Start/StartupSecureAccess.cs#L85)).

## 8. Networking

- **Inbound:** one HTTP listener, container port **80** (IIS). App Service terminates public TLS; restrict the app origin to Front Door/WAF or approved callers as appropriate. Do not expose SQL, Redis, or storage ports through the web container.
- **Outbound:** HTTPS (443) to Storage, backend APIs, DfE Sign-in, Companies House, Schools Financial Benchmarking, Compare School Performance, Azure Maps and OS Places. SQL Server uses its configured SQL endpoint (commonly TCP 1433); Redis uses the configured endpoint/TLS port. Confirm actual endpoint ports from environment configuration. The checked-in Ofsted base URL is HTTP and should be reviewed.
- **Proxy awareness:** public SAML callback and redirects must use the external HTTPS origin. Set `PublicOrigin` and a strict forwarded-host allowlist when behind Front Door/WAF; never trust arbitrary forwarded headers.
- **App Service network setup:** use VNet integration and private endpoints/private DNS for private SQL, Redis, and Storage where supported. Apply outbound route/firewall policy deliberately; third-party APIs need controlled Internet egress. Use App Service access restrictions/private endpoint for inbound restriction.
- **Ingress/network policy:** App Service uses its platform ingress and access restrictions, not Kubernetes `Ingress` or `NetworkPolicy`. If the service is instead deployed to AKS, use a Windows node pool, an ingress controller that supports Windows workloads, and namespace/network policies for egress allowlists.

## Recommended Dockerfile

This is the image-assembly Dockerfile for the proposed pipeline contract. It requires the existing Windows CI build to place a **Release filesystem-publish output** under `containerisation/publish/` before `docker build`. It deliberately does not pretend the current Web Deploy ZIP is an expanded site. The probe path must be implemented and exempted from app-level authentication before enabling the `HEALTHCHECK`.

The final base is the Microsoft .NET Framework 4.8.1 ASP.NET image on Windows Server Core LTSC 2022, which supports the app's .NET Framework 4.8 target and is documented as an App Service-cached image. Build and run this on a Windows container host with a compatible LTSC 2022 engine. **This Dockerfile has not been built or run in this macOS environment.**

```dockerfile
# escape=`

# The CI pipeline builds the application and puts only the filesystem-published
# site under containerisation/publish before building this image.
FROM mcr.microsoft.com/windows/servercore:ltsc2022 AS published-site
SHELL ["powershell", "-NoLogo", "-ExecutionPolicy", "Bypass", "-Command", "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue';"]
WORKDIR C:\site
COPY publish/ C:/site/
RUN if (-not (Test-Path C:\site\Web.config)) { throw 'publish/ must contain the published Web.config at its root.' }

FROM mcr.microsoft.com/dotnet/framework/aspnet:4.8.1-windowsservercore-ltsc2022 AS runtime
SHELL ["powershell", "-NoLogo", "-ExecutionPolicy", "Bypass", "-Command", "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue';"]
WORKDIR C:\inetpub\wwwroot
COPY --from=published-site C:/site/ C:/inetpub/wwwroot/

# Bulk-upload code uses Path.GetTempPath(). Keep temporary writes out of the
# application directory and grant IIS workers access only to this directory.
RUN New-Item -ItemType Directory -Force C:\Temp | Out-Null; `
    icacls C:\Temp /grant "IIS_IUSRS:(OI)(CI)M" /T | Out-Null
ENV TEMP=C:\Temp
ENV TMP=C:\Temp

EXPOSE 80

# Add /health/live in the application and exempt it from app-level auth first.
HEALTHCHECK --interval=30s --timeout=10s --start-period=120s --retries=3 CMD ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", "try { $response = Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost/health/live' -TimeoutSec 5; if ($response.StatusCode -ne 200) { exit 1 } } catch { exit 1 }"]
```

Official platform reference: [Configure a custom container for Azure App Service](https://learn.microsoft.com/en-us/azure/app-service/configure-custom-container?tabs=windows).

## Recommended `.dockerignore`

This ignore file assumes the Docker build context is `containerisation/` and CI places only deployable files in `containerisation/publish/`. It excludes the report, local prompt, source checkout, and all other context content by default.

```dockerignore
**
!publish/
!publish/**
```

Example build invocation from the repository root, on a compatible Windows container builder after the pipeline has staged the publish output:

```powershell
docker build --pull --tag <acr-name>.azurecr.io/gias-web:<commit-sha> `
  --file containerisation/Dockerfile containerisation
```

## Step-by-step migration plan

### Phase 1 - Work before containerisation

1. Confirm the target App Service plan supports Windows custom containers and Windows Server Core LTSC 2022; decide the Windows build agent and ACR ownership.
2. Compare effective production App Service values with `Web.config`. Explicitly verify OWIN startup, IdP metadata/entity ID, callback/public origin, environment label, main API endpoints, storage, and feature flags.
3. Remove and rotate the checked-in Digest salt; audit actual Key Vault/App Service values and image artifacts without printing secrets in logs.
4. Implement anonymous live/ready/startup health routes; configure app-auth bypass narrowly for those routes. Test that liveness does not fail because SQL, Redis, or an optional public API is unavailable.
5. Resolve the `Edubase.Indexer` WebJob reference and decide if it is a separate deployable worker.
6. Define runtime configuration keys, required-vs-optional validation, private endpoints/DNS, allowed outbound FQDNs/ports, logging, and session/cookie behavior across multiple instances.
7. Fix and test cleanup of temporary upload files, especially validation/error/exception branches; define and monitor the temp quota.

### Phase 2 - Container build implementation

1. Preserve the current Windows npm/MSBuild toolchain initially. Continue `npm ci`, `npm run buildCi`, NuGet restore, Release build and web precompilation.
2. Add a filesystem publish artifact and inspect its contents; do not feed a Web Deploy ZIP directly to `COPY`.
3. Stage that clean output at `containerisation/publish/`, verify `Web.config`, compiled assemblies, static assets, views/resources, and any required runtime files.
4. Build the Windows image with the recommended Dockerfile on a compatible Windows 2022 container host; publish to ACR. Scan, sign, and pin the released image digest.
5. Configure App Service for the custom Windows image, port 80, managed-identity ACR pull, App Service health check path, Key Vault references, and the required network integration.

### Phase 3 - Local and integration testing

1. Build on a Windows Server 2022 container host; `docker build` from this macOS host is not a valid Windows-image test.
2. Run the image with non-production test config and verify IIS starts, the health route returns 200 unauthenticated, app content is readable, temp uploads work and clean up, and no files are written to the app root.
3. Test required Azure Storage, backend API, SQL/Redis (if enabled), and SAML connectivity from the container network. Verify TLS trust, DNS, forwarded headers, SAML callback/metadata, and cookies across restart/scale-out.
4. Exercise bulk uploads, generated downloads, cache invalidation, scheduled logger behavior, application recycle, dependency outage, and memory/disk under representative concurrency.
5. Confirm logs/telemetry are visible centrally and that no secrets are present in image metadata, layers, logs, or published `Web.config`.

### Phase 4 - CI/CD changes

1. Keep unit and acceptance tests in the existing pipeline; continue using Windows agents for .NET Framework builds.
2. Add an explicit filesystem publish artifact while retaining the existing ZIP deployment until the container path is proven.
3. Add a Windows-container build agent, Docker build/test, image scan/sign, ACR push, and immutable commit-tag/digest output.
4. Replace Web Deploy deployment with App Service custom-image configuration. Use a staging slot where supported; configure runtime app settings and Key Vault references outside the image.
5. Add smoke tests against the slot for health, anonymous/public routes, SAML login/callback, representative API-backed features, and storage/blob delivery. Promote only after checks pass.
6. Ensure rollback can select the previous image digest and restore prior App Service configuration quickly.

### Phase 5 - Production rollout

1. Deploy first to a non-production slot/environment with production-like private networking and sanitized data.
2. Validate health-probe behavior, sign-in, session affinity/scale-out, data writes, external calls, request-size limits, temp cleanup, logs and alerts.
3. Roll out gradually using a slot swap or controlled deployment; monitor HTTP 5xx/latency, app restarts, CPU/memory, temp disk, Redis/API/SQL errors, and SAML callback failures.
4. Keep a tested rollback image/configuration and explicit Windows base-image patch/rebuild cadence.
5. Revisit migration from .NET Framework/System.Web to modern .NET as a separate strategic effort. That would enable a smaller Linux image and broader hosting options, but it is not required for a Windows App Service custom-container rollout.

## Assumptions and evidence boundaries

- This report treats `Web/Edubase.Web.UI` as the container target because the current deployment template packages and deploys that project to Windows App Service. The Java backend shown in architecture docs is a separate service, not part of this image.
- The default configuration files were inspected; deployed Azure App Settings, Key Vault contents, network rules, current ACR images, traffic volumes, and production App Service plan sizes were not available. Any claims about their live values would be assumptions.
- SQL and Redis are classified as conditional/optional based on blank default connection strings, disabled migration flags, and the cache's local/in-memory mode. Confirm production feature flags and traffic before deciding whether they are required for readiness.
- The WebJob entry appears unresolved because only `webjobs-list.json` references `Edubase.Indexer`; no such project appears in the tracked source list. This needs owner confirmation.
- Resource figures are starting points derived from the app's large request limit, upload/download workflows, and in-memory caching; they are not measured limits. Load testing is required before production sizing.
- The App Service Windows image recommendation is based on Microsoft's current custom-container documentation, which lists the 4.8.1 ASP.NET / Windows Server Core LTSC 2022 image as cached for App Service. Platform availability and supported plan/region combinations must still be confirmed in the target subscription.
