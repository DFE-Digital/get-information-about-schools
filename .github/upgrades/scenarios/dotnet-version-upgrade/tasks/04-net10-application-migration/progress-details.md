# Task 04 migration status review

## Area search view discovery correction (2026-12-04)

- User confirmed Texuna lookup now works after the anonymous user-ID header correction, then reported missing EstablishmentsSearch Index view. MVC searched root views because area controllers had no Core Area metadata; route prefixes and namespaces alone do not supply it.
- Added native Area attributes to all 16 controllers across Establishments, Groups and Governors. Existing attribute URL templates and views are unchanged; no duplicate root views, fallback hacks or compilation exclusions were added. Existing area-to-root shared/controller view fallback remains.
- Three new regression cases obtain actual MVC action descriptors (including area route values), verify all discovered area controllers and root Home metadata, preserve exact search route templates, and resolve the real compiled Establishments Index, Groups GroupResults and Governors Index views. No manual area injection in these new tests. Focused Razor/helper/backend-activation/establishment-search selection: 55 passed, zero failed/skipped. Native UI build succeeded. Evidence: session-state/files/area-view-metadata-tests.txt. Existing unrelated warnings remain; no full UI suite or live page render is claimed.
- Task 04 remains open; Task 05 remains blocked. User Development configuration and manually repaired tracker untouched; no external service calls, commits or deployment. Restart the local application and retry establishment search; complete live page/backend/SQL/authentication journeys still require verification.

## Anonymous backend identity header correction (2026-12-04)

- Working-app request has empty sa_user_id and ::1; migrated request sent ANON and ::1. Original wrapper uses shared LanguageExtensions.GetUserId, extracting only EduClaimTypes.UserId/NameIdentifier and cleaning it. Migrated wrapper's extra sub/identity.Name fallback was incorrect and caused anonymous GenericIdentity("ANON") to become a backend user identifier. Earlier claims that ANON was an expected wire value were wrong; anonymous principal name and outbound header must be distinguished.
- Restored shared original claim-only helper and removed duplicate fallback implementation. Tests verify names/sub/ANON/blank IDs cannot substitute for designated user-ID claims, valid IDs still pass through, and request/body/source headers remain unchanged. Full Texuna run: 129 passed, zero failed/reported skipped; runner reports one pre-existing duplicate lookup case ID omitted from discovery. Native UI build succeeded. Existing warnings remain. Log: session-state/files/backend-user-id-parity-tests.txt.
- Both provided requests contain ::1, so IPv6 rejection is not proven; no IP override/normalization added. Relative URI and missing factory Authorization in the working snapshot indicate a pre-send request, not proof of missing on-wire authentication. No live backend call performed. User must retry to verify whether header correction resolves actual 400. No claim of complete live diagnosis, no secrets logged, no tracker mutation, deployment or commit. Task 04 open; Task 05 blocked.

## Backend content-type / header investigation (2026-12-04)

- User reports invalid content type calling Texuna. Compared original 01f821e50 wrapper/registration with current code: backend Basic auth, sa_user_id, X-Source-IP, ObjectContent JSON payload and multipart text/plain payload workaround remain. Original backend registration did not set Accept; no speculative Accept header added. Wrapper invalid-content-type error is response validation, not proof of an outgoing Content-Type failure. application/json with charset is accepted; text/html/plain is rejected as in Framework.
- Found and restored original financial benchmarking default GIAS/assembly-version User-Agent in Core registration. FSCPD per-request User-Agent remained present. Optional third-party Basic auth/external Ofsted removal remain intentional user decisions, not accidental omissions.
- Deterministic wrapper contract selection: 27 passed; UI header/auth/routing selection: 31 passed, zero failures/skips. Added four content-type cases and extended outgoing-client User-Agent checks. Logs: session-state/files/backend-content-type-tests.txt and backend-header-registration-tests.txt. No live service requests, secrets inspected or response-validation weakening.
- Actual Texuna root cause remains unconfirmed: require sanitized exact exception including media type/status and endpoint path without query/credentials, and whether it occurs on GET or a body/upload request. Possible HTML/redirect/wrong endpoint responses must be distinguished from a real 415 backend rejection. No claim that the user's symptom is fixed. Task 04 remains open; Task 05 blocked.

## Canonical Texuna credential keys (2026-12-04)

- At explicit user direction removed api:Username/api:Password support and the JSON api object. Main backend reads only TexunaApiUsername/TexunaApiPassword; lookup/governor still inherit each missing credential independently. Empty secret placeholders retained. Existing user Development settings already use the canonical names and were not modified.
- Updated acceptance XML settings reader to read TexunaApiPassword into its existing ApiPassword property, avoiding unrelated consumer property renames. Existing Azure/environment/user-secret overrides and acceptance XML legacy password keys require owner-managed renaming; no secrets or external configuration were changed.
- Regression test now proves populated old keys cannot override Texuna credentials or supply credentials when Texuna fields are empty. Layering, client auth/fallbacks and template checks use canonical names. **57 targeted UI tests passed, 0 failed/skipped**; native Web.UI and AcceptanceTests builds succeeded. Acceptance journeys were not run. The target selection excludes the existing empty-Development-connection assertion because of user-populated overrides; no full UI suite success claimed. Existing warnings remain. Log: session-state/files/texuna-credential-key-tests.txt.
- README and configuration mapping updated. No production C# reads of legacy credential keys remain. Historical XML/assessment evidence and explicit retired-key tests retain the old names for provenance. No package changes, tracker mutation, deployment or commit. **Task 04 remains open; Task 05 remains blocked.**

## Optional third-party auth and external Ofsted retirement (2026-12-04)

- User explicitly authorized removing optional financial-benchmarking/FSCPD basic auth and the unused external Ofsted service. Removed the four third-party credential settings and credential handling from their HTTP client registrations. Main/lookup/governor Basic authentication and independent credential fallbacks remain unchanged.
- Removed OfstedService/IOfstedService, the typed registration, six OfstedService settings, ExternalLookupService's Ofsted constructor dependency and unused forwarding methods. Removed obsolete service/mock setup tests and updated configuration inventories. No production C#/JSON/project references to the removed service or optional third-party credentials remain.
- Kept backend-provided Ofsted report URLs, display-policy/link handling, ratings and Feature_Ofsted flags. Existing report-link/controller tests passed. Controller activation now succeeds without any Ofsted endpoint in synthetic configuration; external lookup still delegates financial benchmarking/FSCPD methods normally.
- Added five regression cases: actual outgoing third-party requests have no Authorization header despite complete or partial obsolete credential overrides, plus removed-settings/template checks. Native Visual Studio Web.UI build passed. Full Services suite: **358 passed, 0 failed, 0 skipped** (one retired Ofsted test removed). Targeted UI integration/backend/establishment/group/report-link selection: **127 passed, 0 failed, 0 skipped**. No full UI run claimed; selection excludes the pre-existing inventory assertion requiring an empty Development SQL override, since the user has populated that file and it was not changed. Logs: session-state/files/retired-integrations-services-tests.txt and retired-integrations-ui-tests.txt. Existing unrelated warnings remain; no suppressions/packages changed.
- README and configuration mapping now describe unsupported old credentials and retired external Ofsted settings. git diff --check passed; 15 unique tracker rows preserved. No external services contacted, Development overrides altered, workflow regeneration, deployment or commits.

**This completes the authorized retirement slice only. Task 04 remains open; Task 05 remains blocked.** Earlier inventory/evidence mentioning the external Ofsted client or optional basic-auth support is superseded by this section.

## Configured .NET 4.8 value parity correction (2026-12-04)

- At the user's explicit direction, corrected base appsettings.json to original Web.config configured values from commit 01f821e50: governor timeout 45; FB/FSCPD/Azure timeouts 2; FB/FSCPD retry 1; Azure/OS retries 1,2,2,4; session 00:59:00; sen/suspended true (status remains false); exact original CSP including external origins and nonce marker.
- Earlier descriptions below of false feature defaults, eight-hour session and restricted CSP as preserved behavior were incorrect and are superseded. Configured values must not be replaced by missing/invalid-setting fallbacks. Runtime fallback logic remains unchanged, including governor fallback 30. Base secret placeholders and existing user Development overrides were not changed.
- Added 13 exact-value regression cases. Focused run including existing backend wiring tests: **38 passed, 0 failed, 0 skipped**. Native Visual Studio Web.UI build succeeded; existing unrelated warnings remain. Independently compared all 13 keys directly with original git XML, including exact CSP: all match. git diff --check passed. Log: session-state/files/framework-settings-parity-tests.txt.
- README and configuration inventory/comparison updated. No external services contacted, runtime/browser parity claimed, packages changed, tracker/state mutation, deployment or commits. **Task 04 remains open; Task 05 remains blocked.**

## Backend configuration parity and wiring (2026-12-04)

This authorized backend slice supersedes the 3 December statements below that domain/cache/blob wiring is still missing. It does not complete Task 04; Task 05 remains blocked.

### Implemented

- Restored independent main/lookup/governor timeouts from original IocConfig source at commit 01f821e50: required HttpClient_Timeout (template 30), LookupClient_Timeout fallback 10 and GovernorSearchClient_Timeout fallback 30 on missing/unparseable values. Positive/range validation fails explicitly. Lookup/governor address and credential fields fall back individually to the main values. Original nonempty api credential fields win over root TexunaApiUsername/Password aliases.
- Restored canonical AzureMapsUrl with the earlier AzureMapsBaseAddress alias and wired actual HttpClient timeouts for third-party clients, preserving cookie/retry behavior. Removed factory URL loggers so query strings/API keys are not exposed by default HTTP request logs.
- Added request-scoped main/lookup/governor wrappers and backend domain graph: security, lookup/cached lookup, establishment/group/governor read/write/downloads, downloads, approvals and history. Governor reads receive separate main and governor-search wrappers. Shared formatter/converters and mapper preserve existing JSON/spatial behavior; request clients/storage/wrappers are scoped and disposable.
- Added supporting resources/layout/governor-grid/geographic/data-quality/LA lookup dependencies and all ten SQL-only repository bindings. Host-backed application cache preserves localdev memory semantics; hosted Redis configuration/connection errors fail visibly. Blob account/service configuration is lazy without container creation or permission changes. Hosted distributed session is not configured by these bindings.
- Migrated active HttpClientWrapper off recorder/XML/Glimpse injection to host-backed source-IP settings and structured ILogger metadata, preserving user/source-IP headers, payload formatting, response/error/timeout/499 contracts. Logs omit query strings, bodies, headers, credentials and user IDs. Application Insights provider/export remains unfinished; legacy Admin/log viewer retirement is still non-deferred coding work.
- Restored host-based dotted gias.iebt.* controller/Razor feature reads and false defaults, Logging levels and xSourceIpOverride. The earlier source-IP retirement classification was incorrect. README/configuration mapping now compare all material differences in the supplied manual JSON: root schema/aliases, timeouts/retries, public endpoints/Ofsted, cache/source-IP/features, retired recorder keys, auth/session deferral and restrictive CSP versus approved external-origin/browser requirements.
- Corrected structured assessment queries to solution-relative paths without Web; Texuna/UI historical findings were retrieved successfully. Current source, original registration code and deterministic contract tests remain the implementation evidence.

### Verified evidence

- Native Visual Studio Web.UI and CommonUnitTests builds succeeded. Existing compiler/dependency warnings, including the user-pinned AutoMapper 10.1.1 advisory, remain; no warning suppression or package-version changes were introduced.
- Full Web.UI suite: **945 passed, 0 failed, 0 skipped**, including 25 new backend wiring cases. Full Texuna suite: **123 passed, 0 failed, 0 skipped**, including 23 new wrapper contract cases. Full Services suite: **359 passed, 0 failed, 0 skipped**. Focused Common CacheConfigTests: **6 passed, 0 failed, 0 skipped**, including three new host-configuration/error-propagation cases. Logs: session-state/files/backend-ui-tests.txt, backend-services-tests.txt, backend-common-tests.txt and backend-wrapper-tests/backend-wrapper-tests.trx.
- Controller activation coverage excludes the explicitly deferred AccountController and legacy AdminController, not an accepted permanent Admin deferral. Tests verify real domain calls select main/lookup/governor handlers, credential/timeout/address fallback behavior, scoped identities, local caching, hosted-cache validation, typed timeouts, alias precedence and host feature reads without external SQL/HTTP access.
- Started a real **Development** host on isolated HTTPS/HTTP ports 57288/57287 with SQL explicitly blank and a loopback-only backend on 57299. Trusted HTTPS health returned **200**; existing public Downloads/GenerateAjax/12345678-1234-1234-1234-123456789abc returned **200** with exact JSON `{"status":true,"redirect":"/Downloads/Generated/12345678-1234-1234-1234-123456789abc"}`. The backend received GET /api/download/progress/{id} with the expected synthetic basic auth, source-IP and user-header presence. HTTP health returned **307** to the correct HTTPS endpoint. TLS validation and application authentication were not weakened; no real backend/database/third-party system was contacted.
- Host logs confirmed Development and sanitized wrapper request-path/status/duration metadata without query/payload/header values. A preliminary --Environment=localdev command selected the host environment too; the final run removed that reserved command-line override and README now explains JSON application environment versus host environment. Both validation processes were stopped and the disposable stub removed. Runtime result log: session-state/files/backend-runtime-results.txt.
- The old excluded HttpClientWrapperTest.cs was not restored; new compiling contract coverage is distinct. Broader exclusions/compatibility cleanup remain on the Task 04 worklist. No tracker regeneration/state mutation, publishing, deployment or commits were performed.

### Next Task 04 work / explicit limitations

1. Complete non-deferred Admin/log-viewer retirement, Application Insights provider/export/error-pipeline work and applicable hosted-session setup; review remaining legacy consumers, exclusions/adapters and contract surfaces.
2. Supply approved local/development SQL/schema/data and actual backend dependencies via secrets; verify homepage/About, areas, real lookup/governor/search/download/upload/report journeys, blob/cache behavior and browser CSP/feature needs. Loopback polling and activation tests are not full application or integration parity.
3. Resolve the existing SOAP/WSDL/routing/file/serialization and required warning gates, then run broader contract/UI/acceptance verification as prerequisites permit. Retain the agreed Account/OData/acceptance blockers and AutoMapper pin, not additional silent deferrals.

**Task 04 remains open; Task 05 remains blocked.** The manually repaired 15-row tracker is preserved. No real SQL/backend local journey has yet satisfied the user's completion boundary.

## Configuration completeness correction (2026-12-03)

The user correctly identified that the previous JSON files omitted backend and third-party settings. The templates and relevant consumers are now expanded; this is a scoped configuration correction, not completion of Task 04.

### Implemented and documented

- Added empty endpoint/credential placeholders for Texuna, lookup, governor search, Companies House, financial benchmarking, school spending, Ofsted, OS Places and Azure Maps, plus their public/display settings. Preserved original key names/hierarchy, configured cache lifetimes, timeouts/retries and false Ofsted feature flags. Added the legacy connection-string placeholders and source-consumed notification/forwarded-host/data-quality/sitemap settings. Development JSON inherits the base groups rather than duplicating them.
- Added HostApplicationConfiguration over the existing IApplicationConfiguration abstraction. Registered validated named backend HTTP clients (Texuna/Lookup/GovernorSearch) and typed third-party clients; moved their settings, retry/timeout helpers and Companies House reads off ConfigurationManager. No global legacy-configuration shim was added. Invalid client URLs/incomplete credentials and missing operation-specific API keys fail explicitly without including secret values.
- Connected public Razor links/service names, Ofsted feature reads, the notification-cache setting and forwarded-host allowlist to host configuration. Removed model properties whose only purpose was reading XML settings. Preserved public URL formats, request/authentication behavior, cache/retry semantics and existing fail-closed forwarded-host behavior.
- Updated README local setup and the existing configuration-mapping document with all setting groups, defaults, hierarchical environment overrides, secret handling, omitted legacy keys and supported-versus-pending boundaries. GoogleApiKeyClientSide has no production consumer; dormant recording/Glimpse switches and MVC5/debugger keys were not advertised as working Core settings. Existing auth/OData deferrals remain.

### Verified evidence

- Native Visual Studio Web.UI build succeeded. CLI compilation/test runs succeeded; existing dependency/compiler warnings remain. No package-version changes, warning suppression, live backend requests, publishing, deployment or commits were performed.
- Full Web.UI suite: **920 passed, 0 failed, 0 skipped** (16 configuration cases added to the previous 904). Full Services suite: **359 passed, 0 failed, 0 skipped** (including 13 new service-configuration cases). Logs: session-state/files/configuration-ui-tests.txt and configuration-services-tests.txt.
- Tests verify legacy-key accounting against template/explicit omissions, empty secret/address placeholders, configuration overlays/connection strings, named backend base addresses/basic auth, invalid settings without secret disclosure, typed-service URLs/resolution, public links in actual compiled homepage/layout HTML and forwarded-host allowlist behavior. Service tests cover injected endpoint/key/cache/retry/timeout behavior. External HTTP/SQL calls are isolated; these are not live integration or acceptance tests.
- Started a real Development host on isolated loopback ports 57288/57287 with SQL and backend addresses explicitly blank. Trusted HTTPS `/health` returned **200** and HTTP `/health` returned **307** to the correct HTTPS endpoint; certificate validation remained enabled. Stopped the validation host. No SQL/backend credentials were populated or external systems contacted. The prior live About/homepage SQL failure remains unresolved, not retested as a success.
- `git diff --check` passed. The manually repaired tasks.md was preserved without workflow state mutation/regeneration.

### Still required within Task 04

Complete the remaining Texuna wrapper/domain-service DI and non-deferred legacy configuration retirement/migration, remaining storage/hosted cache consumers and the existing broader coding/contract worklist. Registered named clients and empty Redis/storage placeholders do not complete those paths. Supply approved development SQL/backend dependencies and demonstrate actual rendered SQL-backed pages and representative journeys. **Task 04 remains open; Task 05 remains blocked.**

## Latest implementation evidence (2026-12-03)

User approved the Razor/local-development implementation slice. Task 04 remains in progress; Task 05 remains blocked. The sections below this update retain the earlier review and tracker history.

### Implemented

- Re-enabled standard SDK Razor compilation on build and publish after correcting the full view surface; no views were excluded to make compilation pass. Added root/area imports, converted 48 local MVC5 helper blocks to supported Razor functions, and moved seven shared App_Code helpers to an encoded IHtmlContent implementation.
- Ported incompatible MVC helpers, query/attribute/model usage and asynchronous partial rendering. Preserved the MVC5 area-to-root-controller view fallback before shared views, with a production-registration/real-view-engine lookup test.
- Replaced the shared layout's child action with a SQL-backed notification view component, retaining the two-banner repository limit, ordering, original partials and Notifications-controller exclusion. Canonicalized the principal layout paths.
- Resolved webpack assets relative to the actual host content root; missing or ambiguous bundles now produce an explicit setup error rather than an empty script URL.
- Added empty SQL/map/analytics placeholders to the JSON settings, a local user-secrets ID (including the assembly attribute required because GenerateAssemblyInfo is false), HTTPS launch settings and Development-only process-local session storage. Added setup/prerequisite instructions to README.md. Hosted cache and broader integration wiring remain separate unfinished work.
- Added regression coverage for encoding, collection indices/prefix restoration, banner behavior, asset resolution, user-secrets metadata, area fallback and actual compiled About/layout/banner HTML rendering.

### Verified results

- Native Visual Studio Web.UI build succeeded. CLI Web.UI/dependency rebuild with the persisted project defaults also succeeded with zero errors; existing dependency/compiler warnings remain. No warning suppression or package-version changes were introduced.
- Full Web.UI test suite: **904 passed, 0 failed, 0 skipped**, including **11 new cases**. The two full About rendering cases use a mocked banner repository to isolate SQL; they are not evidence of live database connectivity or end-to-end application parity.
- Started a real Development host on loopback HTTPS/HTTP using its valid development certificate. HTTPS `/health`, the generated stylesheet and hashed bundle returned **200**; HTTP `/health` returned **307** to the correct HTTPS endpoint. TLS validation was not disabled.
- Real HTTPS `/about` and `/` still returned **500** with SQL credentials explicitly blanked for safe verification. The About failure is now the explicit `Configure ConnectionStrings:FrontEndDatabase for local SQL access` error during banner repository activation, not a missing Razor view. The homepage's SQL dependency likewise remains unmet. No external database was contacted or credentials populated.
- Stopped the validation host. Build/test logs are retained under session-state/files; temporary generated Razor diagnostic sources and response bodies are cleaned up separately. No Task 05 work, publishing, deployment or commit was performed in this slice.

### Tracker and next steps

- At the user's explicit direction, tasks.md was manually repaired before implementation: 15 unique task rows, historical descendants nested under Task 04, Task 04 in progress, Task 05 blocked and Task 06 pending. Its 80% describes historical task records, not functional readiness. Workflow regeneration remains paused because the underlying state/reconciliation issue is not verified fixed.
- Supply an approved development SQL connection through user secrets or host configuration and verify the existing schema/data; do not substitute empty repositories or weaken security to claim local success. Repeat real About/homepage journeys with those prerequisites.
- Continue the existing Task 04 worklist: remaining configuration consumers and DI/integrations, unsupported runtime helper paths and non-deferred application cleanup/contracts, then broader local functional validation. Preserve the already agreed authentication/OData/acceptance constraints. Task 04 cannot close on compilation, mocked rendering or liveness alone.

## Review outcome (2026-12-03)

- Reopened Task 04 because its completion gate is unmet. All non-deferred coding and locally running application behaviour belong here, including secret-free JSON configuration templates and setup instructions. Task 05 is on hold.
- Reviewed DOTNET10-UPGRADE-HANDOVER-2026-11-25.md, plan/task/progress records, configuration mapping, decision gates, operational guidance, Web/.editorconfig and current host/configuration/project surfaces.
- Confirmed current project declarations target net10.0, Razor compilation remains disabled, JSON settings are minimal scaffolds, and legacy configuration consumers/production compile exclusions remain. The launch profile uses Development over HTTP while secure cookies/HTTPS need local verification.
- Historical 24 November validation: 893 Web UI tests passed; solution build passed with 86 warnings; frontend build passed with 36 warnings; publish/ZIP health and assets passed, but `/about` and `/` returned HTTP 500. No new build, test execution, application launch, database connection or deployment was performed during this review. Test Explorer exposes 892 stored passed outcomes, not fresh validation of the historical total.
- Updated plan.md, scenario-instructions.md, Task 04/05 descriptions and closure evidence to preserve the user's completion boundary and existing decisions. No application, JSON configuration, pipeline or pre-existing test changes were made.
- Next implementation sequence is documented in task.md: restore Razor, complete configuration/DI and safe placeholder templates, verify local execution with approved dependencies, complete non-deferred migration cleanup/contracts, then collect closure evidence. Guided-mode approval is still required before coding.
- Workflow reconciliation problem: start_task for Task 04 introduced a duplicate Task 04 row in place of Task 02 in generated tasks.md; get_state and tasks.md also disagree on counts. Task 04 and Task 05 were recorded as failed/blocked through complete_task to prevent a false completion claim. Do not treat either the duplicate completed row or the displayed percentage as reliable. Plan/task descriptions remain the scope reference; repair the generated tracker through supported workflow tooling before resuming execution. No manual state-file or generated-task-list repair was attempted.

## Tracker repair attempt (2026-12-03)

- Restored Task 02 through start_task and complete_task using its existing completed documentation evidence; no configuration implementation was performed.
- Reconciled the existing five Task 04 child records with break_down_task. The duplicate disappeared temporarily, but the child records were rendered as top-level orphans. Existing child task descriptions and progress files were preserved.
- A subsequent start_task for Task 04 recreated the duplicate completed Task 04 row and restored older generated content. Tool-returned counts also disagreed with the generated file. Supported operations therefore do not produce a stable repair in this session.
- Stopped further reconciliation attempts to avoid additional history damage. Task 04 remains incomplete and Task 05 remains on hold. The remaining repair requires correction of the workflow tooling/session state; no manual scenario.json or generated task-list edits were made.

## Tracker reconstruction attempt (2026-12-03)

- Backed up the pre-reconstruction tracker to session-state/files/tasks-before-reconstruction-20261203.txt.
- Removed the generated tracker using the repository-relative file tool and confirmed its absence on disk. Closed the saved tracker document in the matching Visual Studio solution, resumed the scenario, and requested regeneration through start_task.
- Regeneration still reproduced stale rows and duplicate Task 04/05 entries rather than a clean list from plan.md. This reproduces the failure even after removing the file; reconstruction is not verified successful. Stop further mutations until the workflow host/session is refreshed. Do not rely on the current percentage, duplicate completion rows or next-task suggestion.
- No application coding, Task 05 release work, production deployment or manual scenario-state editing was performed. Task 04 remains incomplete; Task 05 remains on hold.

## Read-only tracker diagnosis (2026-12-03)

- Compared actual UTF-8 disk contents with the TextDocument in the active EdubaseWeb.sln Visual Studio instance. Both contain the same corrupted tracker and the document is saved. An unsaved editor buffer is therefore not the explanation for the current corruption.
- The on-disk plan contains the six unique top-level tasks in order, 01 through 06, including Task 03 and the updated Task 04/05 gates. The tracker instead contains 16 task rows with 14 unique IDs, duplicates Task 04 and Task 05, omits Task 03, and displays a mismatched 1/6 completion count.
- The on-disk Task 04 description contains the current review, local-runtime requirements and revised completion gate. Previous start_task responses returned the older description without those changes. The workflow response is not a reliable representation of the current task file.
- These observations isolate the discrepancy to the workflow's reading/regeneration path rather than missing plan content or an unsaved tracker document. They do not prove a specific cache implementation, extension defect or that restarting a chat would fix it. The earlier recommendation to restart was unverified and is withdrawn; keep the current conversation/context.
- No workflow state-changing calls, file reconstruction, application changes or new completion claims were made during this diagnostic pass. A safe supported repair/reset path has not yet been established; do not repeat the mutation sequence that reproduced the corruption.

## Partial tracker repair (2026-12-03, subsequent retry)

- Supported reconciliation removed the duplicate Task 04/05 rows. Restored Task 03 and its recorded completion using the existing conversion evidence, including the 12 November blocker-resolution update. Top-level tasks 01 through 06 now appear once each, in plan order.
- Task 04 remains in progress/incomplete, Task 05 remains failed/on hold, and Task 06 remains pending. No migration implementation was performed or completion gate relaxed.
- Repair is not complete: nine historical descendant rows remain outside Task 04's hierarchy and are treated as orphans. The generated list reports 12/15 (80%), whereas get_state reports 3/6 (50%) by excluding those rows. Neither is a validated full migration-completion percentage.
- Three breakdown attempts did not restore the missing parent relationships. Stopped further edits rather than claim success or risk loss of evidence. Historical task/progress documents remain intact. The residual blocker is hierarchy reconciliation and consistent counting, not duplicate IDs or missing Task 03.
