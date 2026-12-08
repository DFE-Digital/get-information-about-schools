# Get Information about Schools

Documentation for this project has now been moved, and can be found within the internal team [Wiki page](https://dfe-ssp.visualstudio.com/s158-Get-Information-About-Schools/_wiki/wikis/s158-Get-Information-About-Schools.wiki/11025/GIAS)



Technical documentation site can be found here [Get Information about Schools documentation](https://dfe-digital.github.io/get-information-about-schools/)

## .NET 10 local development (migration in progress)

Task 04 remains open; these setup steps do not imply that every application route or integration has been migrated. Task 05 release readiness must wait for Task 04 completion.

- Install the .NET 10 SDK and the repository's frontend prerequisites. Use an approved local/development SQL database with the existing front-end schema and data. Do not point local development at production.
- `Web\Edubase.Web.UI\appsettings.json` contains secret-free defaults and placeholders. Optional `appsettings.Development.json` is ignored and local-only; fresh clones do not include it. Set `ConnectionStrings:FrontEndDatabase` through local user secrets or `ConnectionStrings__FrontEndDatabase` in the host environment. Never commit credentials or populated environment-specific files.
- From the repository root, set the connection string and build:

  ```powershell
  dotnet user-secrets set "ConnectionStrings:FrontEndDatabase" "<approved-development-SQL-connection-string>" --project .\Web\Edubase.Web.UI
  dotnet build .\Web\Edubase.Web.UI\Edubase.Web.UI.csproj
  ```

- For local development, build frontend assets from `Web\Edubase.Web.UI` with `npm run buildDev`, or use `npm run buildDevWatch` to rebuild on changes (install locked dependencies with `npm ci` first if absent). `npm run buildCi` is the production-mode CI build, not a replacement for the development scripts. Layouts require the generated CSS and exactly one matching hashed JavaScript bundle.
- Check the HTTPS development certificate with `dotnet dev-certs https --check`; if necessary, create/trust it using `dotnet dev-certs https --trust`. Do not disable secure cookies or certificate validation to work around setup failures.
- Start with `dotnet run --project .\Web\Edubase.Web.UI --launch-profile Edubase.Web.UI`, or select the same profile in Visual Studio. The Development profile uses `https://localhost:57188` (with HTTP on port 57187 redirecting to HTTPS). Session storage is process-local in Development only; hosted distributed-session configuration remains separate work.
- Configuration precedence is base JSON, Development JSON, local user secrets, environment variables, then command-line values. Development JSON inherits the integration settings from the base file; it deliberately does not repeat the entire template. Empty placeholders must be populated from approved development configuration before using the corresponding integration.
- Verify `/health`, `/about`, the home page and referenced assets over HTTPS. `/health` is liveness only. The shared page layout loads notification banners from SQL, so `/about` also requires the configured database. Missing SQL configuration or unavailable dependencies must remain visible errors, not empty-data fallbacks.

Authentication, backend integration and any other non-deferred migration work still require their own Task 04 validation. Consult `DOTNET10-UPGRADE-HANDOVER-2026-11-25.md` and the Task 04 progress record for the latest verified limitations.

### SAML authentication

The host uses Sustainsys.Saml2.AspNetCore2 2.11.3 (MIT) with a separate five-minute external cookie and the application cookie. Set the following flat application keys through user secrets, ignored Development JSON or environment configuration. `owin:appStartup` no longer selects authentication.

| Setting | Meaning |
| --- | --- |
| `AuthenticationMode` | `Disabled` (base default, anonymous pages only), `SecureAccess` or `Simulator`. Simulator is rejected outside `ASPNETCORE_ENVIRONMENT=Development`, regardless of the application's `Environment` value. Disabled sign-in reports unavailability rather than starting a login loop. |
| `ApplicationIdpEntityId` | Existing application/service-provider entity ID. Required for SecureAccess; simulator defaults to its original `http://edubase.gov`. |
| `MetadataLocation` | SecureAccess provider's HTTPS metadata URL. Its entity ID must match this URL, preserving the original configuration contract. |
| `ExternalAuthDefaultCallbackUrl` | Application HTTPS URL ending `/Account/ExternalLoginCallback`, without query or fragment. Local profile: `https://localhost:57188/Account/ExternalLoginCallback`. |
| `PublicOrigin` | Optional external HTTPS application origin, matching the callback origin. Set explicitly when a proxy hides the public scheme/host; do not trust arbitrary forwarded headers. |
| `SASimulatorUri`, `SASimulatorGuid` | Simulator base URI plus its existing instance GUID. The resulting location supplies `/Metadata` and `/Federation`. Development also supports local file metadata; see below. |

For the repository's existing local signed-response simulator, run `Web\LocalSetup.ps1` if its certificate/metadata have not been provisioned (the script also installs/builds frontend prerequisites). Set `AuthenticationMode=Simulator`, `SASimulatorGuid` to an empty string, and `SASimulatorUri` to the absolute **file URI** for `Web\Edubase.AcceptanceTests\.local-signin` (for example `file:///C:/src/get-information-about-schools/Web/Edubase.AcceptanceTests/.local-signin`). Set the local callback URL above and `PublicOrigin=https://localhost:57188`. The acceptance helper generates signed responses locally; `http://localhost/local-signin` is its redirect marker, not a standalone interactive sign-in web page. The hosted simulator instead needs its approved URI and GUID.

The external authentication scheme is fixed to `Saml2`; no `ExternalAuthenticationScheme` setting is needed or read. Register/verify the application entity ID, `/Saml2` metadata URL and `/Saml2/Acs` assertion-consumer URL with the real provider before integration testing. Authentication settings and metadata are validated for enabled modes; missing/invalid settings fail explicitly. No environment-specific IdP values, accounts or certificates are supplied by the template.

Claims are converted using the original production/simulator mappings; only the designated backend user-ID claim is sent to Texuna. Backend roles and saved-search/establishment/MAT landing precedence are retained; the callback's `returnUrl` remains unused for landing, matching original behaviour. Logout clears local application/external cookies only. Cookie name `.AspNet.ApplicationCookie` is retained for clients, but OWIN cookie tickets are not interoperable: users must sign in again after cutover.

SecureAccess incoming SAML signatures require SHA-256 or stronger. Development Simulator mode also accepts legacy RSA-SHA1 signatures for compatibility with the hosted simulator; SHA-1 is obsolete and this exception must not be extended to SecureAccess. Simulator mode is rejected outside Development. Outgoing signatures remain SHA-256 in both modes, signature verification remains enabled, and unsolicited responses remain disabled. The repository's separate local acceptance-test helper already signs with SHA-256. Protocol failures go to `/Unauthorized/LoginFailed` and log failure type/trace ID, not assertion contents. Hosted restart/scale-out testing must verify persistent/shared, protected ASP.NET Core Data Protection keys and SAML request-state/replay behavior across instances. Real provider, browser and approved SQL/backend sign-in verification are still required; isolated HTTPS signed-SAML tests do not establish deployment readiness.

### Backend APIs and third-party settings

The base template includes the following groups. Public website addresses and API addresses are separate where the legacy application distinguishes them; do not substitute a public landing page for an API endpoint. Use absolute HTTP(S) addresses, preserving each service's required path and trailing slash. Supply credentials separately, never inside a URL.

| Integration | Endpoint/display settings | Credentials |
| --- | --- | --- |
| Main backend | `TexunaApiBaseAddress` | `TexunaApiUsername`, `TexunaApiPassword` |
| Lookup backend | `LookupApiBaseAddress` | `LookupApiUsername`, `LookupApiPassword` |
| Governor search backend | `GovernorSearchApiBaseAddress` | `GovernorSearchApiUsername`, `GovernorSearchApiPassword` |
| Companies House | `CompaniesHouseBaseUrl` | `CompaniesHouseApiKey` |
| Financial benchmarking | `FinancialBenchmarkingURL` (public), `FinancialBenchmarkingApiURL` (API) | None; optional Basic auth removed |
| School spending service | `FscpdHomeUrl` (homepage), `FscpdURL` (service), `FscpdServiceName` (display name) | None; optional Basic auth removed |
| OS Places | `OSPlacesUrl` | `OSPlacesApiKey` |
| Azure Maps | `AzureMapsUrl` (earlier migration alias `AzureMapsBaseAddress` accepted if empty) | `AzureMapsApiKey` |
| Optional analytics | Existing script/link behavior; CSP still applies | `GoogleTagManagerKey`, `ClarityKey` |

The template also contains cache lifetimes, integration timeouts/retry intervals, Ofsted and `gias.iebt.*` feature flags, logging levels, `xSourceIpOverride`, notification-cache lifetime, forwarded-host allowlist, data-quality/sitemap settings and connection-string placeholders. See the [configuration mapping](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/02.01-config-surface-mapping/configuration-mapping.md#implemented-json-inventory-3-december-2026) for the full inventory, defaults and comparison with the supplied manual-migration settings.

Backend timeouts remain independently configurable in seconds: `HttpClient_Timeout` is required (template 30); missing/unparseable `LookupClient_Timeout` falls back to 10 and `GovernorSearchClient_Timeout` to 30, matching the Framework implementation. The template uses the original configured governor timeout of 45 seconds. Parsed nonpositive/out-of-range values fail explicitly. Lookup/governor addresses and each empty credential field independently fall back to the main backend values. Third-party factory clients also use their configured timeouts, alongside the existing retry policies.

The template restores the original configured FB/FSCPD/Azure timeouts of 2 seconds, FB/FSCPD retry interval `1`, Azure/OS retry intervals `1,2,2,4`, session duration `00:59:00`, and enabled `gias.iebt.sen`/`gias.iebt.suspended` flags (`gias.iebt.status` remains false). These are configured .NET 4.8 values, not missing-setting fallbacks.

Settings are at the JSON root, except `ConnectionStrings` and `Logging`.

For example, set backend values outside source control:

```powershell
dotnet user-secrets set "TexunaApiBaseAddress" "<approved-development-backend-base-address>" --project .\Web\Edubase.Web.UI
dotnet user-secrets set "TexunaApiUsername" "<development-username>" --project .\Web\Edubase.Web.UI
dotnet user-secrets set "TexunaApiPassword" "<development-password>" --project .\Web\Edubase.Web.UI
```

For environment variables and Azure App Service application settings, use the flat names `TexunaApiUsername` and `TexunaApiPassword`. Hierarchical connection keys use double underscores: `ConnectionStrings:FrontEndDatabase` becomes `ConnectionStrings__FrontEndDatabase`. The old `api:Username`/`api:Password` keys (including `api__Username`/`api__Password`) are no longer read. Rename existing user-secret/Azure overrides and the acceptance XML password key to the Texuna names; do not commit secret values.

The unused external Ofsted service and its settings have been removed. Ofsted report URLs still come from backend establishment data; ratings and Ofsted feature flags remain. Financial benchmarking/FSCPD clients do not send Basic auth, even if obsolete credential settings are supplied. Main/lookup/governor backend authentication is unchanged.

Backend calls preserve `sa_user_id`, `X-Source-IP`, JSON body formatting and original multipart content types. The wrapper expects JSON responses; an invalid-content-type exception describes the response media type/status, not necessarily a rejected request body. Do not resolve it by accepting HTML as JSON. Financial benchmarking sends the original `GIAS/<assembly-version>` User-Agent; FSCPD retains its request User-Agent.

The named clients `Texuna`, `Lookup` and `GovernorSearch` are now connected through scoped wrappers to the establishment/group/governor, lookup/security, download, approval and change-history services. Supporting controller dependencies and the ten SQL-only repository bindings are registered. Invalid/missing addresses and incomplete credential pairs fail when the client is resolved rather than preventing health-only startup. Both basic-auth fields may be empty only for an explicitly unauthenticated development endpoint.

Application caching reads host settings: `localdev` uses the existing in-process cache; hosted environments require `ConnectionStrings:Redis`. Blob content reads `ConnectionStrings:DataConnectionString` lazily; registration does not create containers or change permissions. Neither configures hosted distributed session. No Table Storage path was restored for SQL-only data areas.

A real HTTPS host has exercised download-progress polling through a loopback backend with synthetic credentials; main/lookup/governor routing is separately verified with deterministic handlers. **Actual development SQL/backend journeys remain unverified.** Account SAML wiring and isolated signed-response validation are implemented; real-provider/browser/SQL/backend sign-in remains unverified. Legacy Admin cleanup plus Application Insights provider/export configuration remain Task 04 work. Wrapper logs contain request metadata, not query strings, credentials, headers or bodies; built-in factory URL logging is removed for these clients. The old recorder switches do not configure this logging. The base CSP now preserves the original Framework external-origin allowlist and nonce marker; actual maps/analytics/browser behavior still requires verification.
