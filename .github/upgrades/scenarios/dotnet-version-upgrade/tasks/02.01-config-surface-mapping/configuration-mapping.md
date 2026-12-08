# Configuration Mapping (Task 02.01)

## Authentication implementation and local configuration (7 December 2026)

- Account authentication deferral is superseded by user-authorized SAML implementation. Core host registers application/external cookies and Sustainsys.Saml2.AspNetCore2 2.11.3 for enabled modes. `AuthenticationMode` explicitly selects `Disabled` (base default), `SecureAccess` or Development-only `Simulator`; `owin:appStartup` is retired and is not read. No global legacy-configuration bridge is used.
- Root keys `ApplicationIdpEntityId`, `ExternalAuthDefaultCallbackUrl`, `MetadataLocation`, `PublicOrigin`, `SASimulatorUri` and `SASimulatorGuid` are implemented and included as placeholders in base JSON. The external scheme is fixed to Saml2; migration-only ExternalAuthenticationScheme is removed and not read, at user direction. Production retains original metadata-URL/entity-ID mapping. Simulator retains original http://edubase.gov default audience and URI+GUID Metadata/Federation layout, with file metadata support for the existing local signed-response helper. Enabled settings are validated, HTTPS callback is required and simulator is rejected outside the Development hosting environment. See README SAML setup instructions.
- Application cookie retains original name and configured 59-minute/sliding expiry; temporary external cookie is five minutes and cleared after consumption/logout. Both are Secure/HttpOnly/Lax; the SAML handler's separate correlation cookie supports the cross-site assertion POST. The external cookie is explicitly authenticated, never the challenge-only SAML handler or existing application cookie. Original claim conversion, backend roles and landing precedence are retained.
- SecureAccess retains the SHA-256 incoming minimum. At explicit user direction, Development Simulator accepts incoming RSA-SHA1 for the actual hosted simulator's legacy signatures; Simulator remains forbidden outside Development. Outgoing signatures remain SHA-256 and unsolicited responses remain disabled in both modes. Logout is local-only. Real-provider/browser/approved SQL/backend verification and hosted key persistence/request-state/replay behavior across instances remain Task 04 gates.
- At user direction appsettings.Development.json is now ignored and untracked, not a committed template. Never assert its contents in repository tests. Base JSON remains secret-free; preserve user-secret/environment override precedence. Earlier statements below about committed Development placeholders and deferred auth wiring are superseded.

## Correction: configured .NET 4.8 values (4 December 2026)

Direct verification of original Web.config at commit 01f821e50 confirms the user's supplied values match the original configured governor timeout (45), FB/FSCPD/Azure timeouts (2), FB/FSCPD retry interval (1), Azure/OS retry intervals (1,2,2,4), session duration (00:59:00), true sen/suspended flags and broader CSP. The base JSON now restores all these values at the user's explicit direction. Earlier rationale incorrectly substituted missing/invalid-setting fallbacks or migration-template defaults for configured values; eight hours was not the original configured session duration. Runtime fallback logic remains unchanged, including governor fallback 30; base secret placeholders and existing user Development overrides remain unchanged.

## Implemented JSON inventory (3 December 2026)

Updated 4 December 2026 following original IocConfig source review and comparison with the user's successful manual migration. This update supersedes the original design suggestions and hotspot counts below. The inventory includes source-only settings absent from legacy Web.config, not just XML keys. Values are not copied from XML: all endpoint, username, password, API-key, SQL/server/database and connection-string placeholders are empty. Development JSON overrides the local environment/friendly-error/SQL placeholder only and inherits the other groups. Preserve host layering: base JSON, environment JSON, Development user secrets, environment variables, then command-line values.

The migration retains established application key names except the explicit user-approved credential rename. `HostApplicationConfiguration` adapts host `IConfiguration` to the existing `IApplicationConfiguration` interface for migrated consumers; it does not change `ConfigurationManager` globally. Main credentials now use only flat `TexunaApiUsername` and `TexunaApiPassword` in JSON, Azure/environment settings and user secrets. The old api object and api credential aliases are removed; existing legacy overrides and the acceptance XML password key must be renamed by the environment owner.

| Group | Committed keys | Implementation/defaults and limitations |
| --- | --- | --- |
| SQL | `ConnectionStrings:FrontEndDatabase`, `SQLServer`, `SQLDatabase`, `Environment` | Current SQL host/repository configuration. Local SQL needs an approved connection, existing schema and data. `Environment` remains `localdev`; ASPNETCORE_ENVIRONMENT independently selects the Development host layer. |
| Storage/cache | `ConnectionStrings:DataConnectionString`, `ConnectionStrings:Redis` | Host-backed blob account/service and application-cache bindings now exist. Blob config is validated lazily without container creation. Localdev uses existing memory caching; hosted application caching requires Redis and propagates connection failures. Hosted distributed session remains separate work. Do not reconnect the ten SQL-only data areas to Table Storage. |
| Main backend | `TexunaApiBaseAddress`, `TexunaApiUsername`, `TexunaApiPassword`, `HttpClient_Timeout`, `xSourceIpOverride` | Named factory client `Texuna` and scoped wrapper/domain services, basic auth, no automatic cookies. Timeout required; template 30 seconds. Only Texuna credential keys supported; lookup/governor empty credentials still inherit them individually. Source-IP override remains active, blank by default. |
| Lookup backend | `LookupApiBaseAddress`, `LookupApiUsername`, `LookupApiPassword`, `LookupClient_Timeout` | Named client and keyed scoped wrapper; lookup/security/cached-lookup graph registered. Missing/unparseable timeout falls back to 10 seconds. Whitespace address and each empty credential independently fall back to main values. |
| Governor backend | `GovernorSearchApiBaseAddress`, `GovernorSearchApiUsername`, `GovernorSearchApiPassword`, `GovernorSearchClient_Timeout` | Named client and keyed scoped search wrapper; governor reads retain separate main and search wrappers. Configured template 45 seconds; missing/unparseable timeout falls back to 30 seconds. Address/credential fallback rules match lookup. |
| Companies House | `CompaniesHouseBaseUrl`, `CompaniesHouseApiKey` | Public links and registered service read host configuration; obtain approved development values. |
| Financial benchmarking | `FinancialBenchmarkingURL`, `FinancialBenchmarkingApiURL`, `FinancialBenchmarkingCacheHours`, `FBService_Timeout`, `FBService_RetryIntervals` | Separate public/API addresses, typed HTTP client; configured cache 72 hours, timeout 2 seconds, retry interval 1 second. Optional basic auth removed at user direction. |
| School spending | `FscpdHomeUrl`, `FscpdURL`, `FscpdServiceName`, `FscpdCacheHours`, `FscpdClient_Timeout`, `FscpdClient_RetryIntervals` | Homepage, service and display-name settings; typed client. Configured cache 72 hours, timeout 2 seconds, retry interval 1 second. Optional basic auth removed at user direction. |
| Ofsted flags | `Feature_Ofsted_ShowRatings`, `Feature_Ofsted_ShowBulkUpdateGuidance` | Both false; controller/view consumers now read host configuration. No SQL migration flags are reintroduced. |
| Establishment flags | `gias.iebt.sen`, `gias.iebt.status`, `gias.iebt.suspended` | Host-backed controller/Razor reads replace the uninitialized static Feature provider. Original configured sen/suspended true and status false restored. These dotted feature names are not SQL migration flags. |
| OS Places | `OSPlacesUrl`, `OSPlacesApiKey`, `OSPlacesApiServices_Timeout`, `OSPlacesApiServices_RetryIntervals` | Typed client; configured timeout 10 seconds, retry intervals 1,2,2,4 seconds. |
| Azure Maps | `AzureMapsUrl`, `AzureMapsApiKey`, `AzureMapService_Timeout`, `AzureMapService_RetryIntervals` | Original source key restored; earlier migration alias `AzureMapsBaseAddress` accepted only when canonical key is empty. Typed client, timeout 2 seconds, retry intervals 1,2,2,4 seconds. The original base address was configurable, not fixed. |
| Analytics | `GoogleTagManagerKey`, `ClarityKey` | Optional existing view consumers; blank keys, original Framework CSP external-origin allowances restored. Actual browser behavior remains unverified. |
| Notification banners | `NotificationBannerCacheExpirationInSeconds` | SQL repository reads the adapter; configured/fallback 300 seconds. Layouts still require SQL. |
| Forwarded links | `AllowedForwardedHostNames` | Existing URL helper reads host configuration; forwarded hosts remain fail-closed unless explicitly allowed. Does not configure forwarded-header middleware or proxy trust. |
| Data quality/sitemap | `DataQualityUpdatePeriod`, `SitemapCacheDays`, `SitemapExcludeApi` | Current controller consumers use injected configuration; template preserves 7 days, 21 days and 0 respectively. Remaining route dependencies still require runtime verification. |
| Session and headers | `SessionExpireTimeSpan`, `Content-Security-Policy`, `AllowedHosts` | Existing host middleware/options; original 59-minute session and exact original CSP restored, existing wildcard host template. Configure approved host restrictions for deployment; release readiness remains blocked. |
| Errors | `EnableErrorReporting`, `EnableFriendlyErrorPage` | Preserved configuration surface. Legacy ExceptionHandler still uses XML and is not the active Core error pipeline; these keys do not establish logging/error-page parity. |
| Logging | `Logging:LogLevel:Default`, `Logging:LogLevel:Microsoft.AspNetCore` | Information/Warning defaults. Wrapper ILogger records method, path without query, status, duration/failure, without headers/bodies/identity. Factory URL loggers removed to avoid query/API-key leakage. Application Insights provider/export configuration is not established by these keys. |

Named and typed clients validate absolute HTTP(S) addresses with no embedded credentials when resolved, not at health-only startup. Credential pairs after fallback must be complete or both absent (only suitable for an explicitly unauthenticated development stub). Parsed timeouts must be positive and within HttpClient limits. Third-party factory timeout configuration now accompanies existing service timeout/retry policies; FSCPD timeout remains required, matching original source. Missing API keys fail at the relevant operation without including secret values in the error. No external backend/third-party requests are part of configuration regression tests.

### Comparison with the supplied manual-migration JSON (4 December 2026)

| Reference surface | Decision / remaining difference |
| --- | --- |
| `AppSettings` container | Not this host's schema. Put application keys at root; retain `ConnectionStrings` and `Logging` objects. No automatic flattening/global ConfigurationManager bridge. Numeric/boolean JSON values and equivalent strings work through IConfiguration. |
| `TexunaApiUsername`, `TexunaApiPassword` | Sole supported main credential keys, matching supplied names; legacy api keys no longer read, at explicit user direction. |
| Main/lookup/governor timeouts 30/10/45 | Template now matches original configured values 30/10/45. Missing/unparseable lookup/governor fallbacks remain 10/30, distinct from configured values. |
| `AzureMapsUrl` | Restored original name with the earlier migration alias for compatibility. |
| `xSourceIpOverride` | Restored injected backend rate-limit header setting. Earlier classification as retired was incorrect. |
| `Logging`, error-reporting switches | Logging levels added and wrapper telemetry migrated. Error keys retained, but complete Core error/telemetry parity and Application Insights export remain open. |
| `EnableApiLogging`, `ApiTraceSessionRetentionCount` | Retired recorder/Glimpse switches, not controls for the new ILogger metadata path. Admin viewer cleanup still requires implementation. |
| Dotted `gias.iebt.*`, Ofsted flags | Restored host feature reads and original configured sen/suspended true, status false; Ofsted flags remain false. |
| FB/FSCPD/Azure 2-second timeouts, retry `1` or `1,2,2,4`; OS retries | Template now matches original configured values and supplied reference. Runtime fallback behavior is unchanged. External Ofsted service retired. |
| Cache periods, data quality, sitemap, notification cache | Existing 72-hour, 7-day, 21-day, 0 and 300-second values retained. |
| Public/API URLs and API keys | Inventory includes supplied Companies House, financial benchmarking, FSCPD, Azure Maps, OS Places and analytics settings. External Ofsted service and optional FB/FSCPD basic auth removed at user direction. Deployment addresses/keys remain empty placeholders. |
| Broader `Content-Security-Policy` | Exact original Web.config policy restored, matching supplied reference, including analytics/maps/script/font/performance-service origins. Nonce marker and security directives preserved. Actual browser verification still belongs to Task 04. |
| IdP/entity/metadata/callback, `SASimulatorGuid`/`SASimulatorUri` | Implemented with explicit AuthenticationMode and Core SAML/external cookie wiring; environment-specific values remain placeholders. See 7 December update above. |
| `SessionExpireTimeSpan` 00:59 | Original configured 59-minute duration restored. Development session storage is separate from hosted distributed-session wiring. |
| SQL, Redis, blob connections and `AllowedHosts` | Existing placeholders/host setting retained. Application cache and blob DI now consume host settings; actual SQL/Redis/blob connectivity and deployment host restrictions remain unverified. |
| `GoogleApiKeyClientSide` | No production consumer; acceptance-test-only old setting is not advertised as a working browser integration. |

Use `ASPNETCORE_ENVIRONMENT=Development` to select the host layer and the application's JSON/user-secret `Environment=localdev` for cache/SQL behavior. Do not pass `--Environment=localdev`: that command-line key also selects the ASP.NET Core host environment and would bypass Development-only setup.

### Intentionally omitted or deferred surfaces

- `api:Username`, `api:Password`: replaced by TexunaApiUsername/TexunaApiPassword at explicit user direction. Old settings are not fallbacks. Rename Azure/environment/user-secret overrides and acceptance XML configuration; no environment secrets are automatically copied.
- `FinancialBenchmarkingUsername`, `FinancialBenchmarkingPassword`, `FscpdUsername`, `FscpdPassword`: optional third-party Basic auth removed at explicit user direction. Old configuration values are no longer read or sent as headers; main/lookup/governor backend auth remains.
- `OfstedService_BaseAddress`, `OfstedService_Username`, `OfstedService_Password`, `OfstedService_CacheHours`, `OfstedService_TimeoutSeconds`, `OfstedService_RetryIntervals`: unused external service, interface, forwarding methods and DI dependency removed. Backend-provided Ofsted report links, ratings and feature flags remain intact. ExternalLookupService now resolves without an Ofsted endpoint.
- `webpages:Version`, `webpages:Enabled`, `ClientValidationEnabled`, `UnobtrusiveJavaScriptEnabled`: MVC5 engine/client-validation switches, not ASP.NET Core configuration.
- `RouteDebugger:Enabled`: retired Framework route debugger.
- `GoogleApiKeyClientSide`: no production consumer found; the old name remains only in acceptance-test settings. Current mapping integrations use Azure Maps/OS Places. Do not copy the obsolete browser key into the host template.
- `EnableApiLogging`, `ApiTraceSessionRetentionCount`: legacy Texuna recording/Glimpse surfaces are not re-enabled. The active wrapper uses injected ILogger; remaining Admin/log-viewer consumers need retirement in Task 04, with Application Insights as the agreed destination. `xSourceIpOverride` is active and is listed above, not retired.
- `owin:appStartup`: retired OWIN startup selector, replaced by explicit `AuthenticationMode`. SAML and SASimulator settings are implemented; actual environment-provider verification remains outstanding, as detailed above.
- EF6 providers are registered in code. Binding redirects, system.web, Glimpse, custom HTTP modules and WCF section declarations are not JSON app settings. OData/service contract decisions retain their existing gates.
- Remaining legacy auth/error/Admin consumers are not made host-aware by adding keys. Their non-deferred migration/retirement and broader runtime validation remain Task 04 work. Active backend wrappers, domain services, application cache and blob registrations now use the host configuration path. No global legacy-configuration bridge was added.

### Validation and readiness boundary

Regression coverage accounts for XML and source-only keys against the JSON template/explicit omission list, empty placeholders, layering, timeout/fallback rules, wrapper contracts, controller activation, distinct main/lookup/governor routing, cache failures and host feature reads. Separate service tests cover configured URLs/keys/cache/retry/timeout behavior. A real Development host also completed HTTPS download-progress polling through a loopback-only backend with synthetic auth and verified user/source-IP headers. These checks are not evidence of working development SQL, real backend connectivity, authentication or acceptance journeys. Task 04 remains open; Task 05 remains blocked.

## Original assessment/design record (historical)

## 1) Source inventory (non-secret)

| Source file | Type | Purpose highlights |
|---|---|---|
| `Web/Edubase.Web.UI/Web.config` | Primary runtime config | `connectionStrings`, extensive `appSettings`, `system.web`, `runtime` binding redirects, `system.webServer` handlers/modules/rewrite/security, custom sections (`glimpse`, `httpAuthModule`, `entityFramework`) |
| `Web/Edubase.Web.UI/Web.Debug.config` | Transform | Original Framework transform; currently no appSettings entries |
| `Web/Edubase.Web.UI/Web.Release.config` | Transform template | Replaced with ASP.NET Core-compatible empty transform; currently no appSettings entries |
| `Web/Edubase.Data/App.config` | Library config | EF6 config section/providers + binding redirects |
| `Web/Edubase.Services/App.config` | Library config | EF6 config + ServiceBus settings + binding redirects |
| `Web/Edubase.Services.Texuna/app.config` | Library config | Binding redirects |
| `Web/Edubase.Common/app.config` | Library config | Binding redirects |
| `Web/Edubase.Web.Resources/app.config` | Library config | Binding redirects |
| `Web/Edubase.Services.TexunaUnitTests/app.config` | Test config | Binding redirects (test runtime) |

## 2) Current configuration precedence and target precedence

### Current (.NET Framework)
1. Base XML config (`Web.config` / `App.config`)
2. Build transforms (`Web.Debug.config`, `Web.Release.config`, etc.)
3. Environment/host-level overrides (local/azure external config and secrets)
4. Runtime `ConfigurationManager` reads from final merged config

### Target (.NET 10 / ASP.NET Core)
1. `appsettings.json` (base)
2. `appsettings.{Environment}.json`
3. Secret providers (User Secrets in dev, managed secret store/env vars in hosted envs)
4. Environment variables / command-line overrides
5. `IConfiguration` / `IOptions<T>` consumers

## 3) Key mapping table

| Current surface | Examples (non-secret) | Target shape | Notes |
|---|---|---|---|
| `connectionStrings` | `DataConnectionString`, `Redis`, `FrontEndDatabase` | `ConnectionStrings:{Name}` | Keep values out of committed files; resolve via secret providers/env-specific config |
| Feature flags in `appSettings` | `Feature_*Migration`, `Feature_Ofsted_*` | `FeatureFlags` or dedicated options section | Preserve current defaults/behavior; keep ownership with product/domain owners |
| Service endpoints/timeouts/retry settings | `*BaseAddress`, `*Timeout*`, `*RetryIntervals` | Typed options per integration (`Lookup`, `Texuna`, `Fscpd`, `Ofsted`, `OSPlaces`, `AzureMaps`) | Convert to strongly typed options with validation |
| Authentication/session settings | `owin:appStartup`, `ApplicationIdpEntityId`, `MetadataLocation`, `SessionExpireTimeSpan`, `SASimulator*` | Auth options + cookie/session options + environment-specific auth settings | Preserve SAML/cookie/anti-forgery semantics during migration |
| Security headers/content policy | `Content-Security-Policy`, header settings under `system.webServer/httpProtocol` | ASP.NET Core middleware/header policies | Preserve security posture and ordering |
| `system.web` and `system.webServer` pipeline config | handlers/modules/rewrite/customErrors/httpRuntime/requestFiltering/static content | ASP.NET Core middleware + endpoint routing + static file/rewrite/exception handling setup | Requires ordering parity analysis in later migration tasks |
| Service WSDL handler mapping | `ServiceWSDLHandler` for `service.wsdl` | Endpoint/route mapping preserving `service.wsdl` behavior | Must preserve existing external contract and redirect behavior |
| EF6 and provider config | `entityFramework` section, `DbProviderFactories` entries | EF6 + provider registration approach under .NET 10 migration constraints | EF6 retention confirmed; provider behavior must be preserved |
| Legacy custom sections | `httpAuthModule`, `glimpse`, `system.serviceModel` extension declarations | Middleware/options and targeted replacement/removal decisions | Do not assume one-for-one replacements; validate actual runtime usage |

## 4) Configuration access hotspots

- `ConfigurationManager` access remains widespread (116 matches, 41 files).
- Highest concentration: `Web/Edubase.Web.UI/App_Start/IocConfig.cs` (36 matches).
- Additional hotspots: `Edubase.Services` external integration services, `Edubase.Data` repositories, view models/views using direct app setting reads.

## 5) Secret-handling policy for migration artifacts

- Do **not** copy secret values into scenario/task markdown.
- Record only key names and semantic purpose.
- Use placeholders in mapping docs and rely on environment/user secrets at execution time.
- Treat acceptance-test `devsecrets.gias.config.alwaysignore` as an external prerequisite (already tracked as blocker).

## 6) Open/linked decision constraints affecting this mapping

- SQL migration assumption is fixed for ten flagged data areas (no Table Storage expected there by .NET 10 implementation).
- Logging/API recording target is fixed: Application Insights, admin log viewer retired.
- OData disposition remains deferred pending deeper runtime verification.
- Acceptance-test environment access remains an explicit external blocker.
