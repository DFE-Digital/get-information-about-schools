# .NET 10 upgrade developer handover

Prepared: 25 November 2026. Validation evidence below is from 24 November, not a fresh test run.

## Azure pipeline missing appsettings.Development.json fix (18 December 2026)

`appsettings.Development.json` is intentionally ignored and local-only, so it is absent from clean Azure checkouts. The Web.UI project explicitly required it as content, causing `MSB3030`. Removed that project item; the tracked secret-free `appsettings.json` remains published, while local development overrides continue to work when the optional file exists. Web.UI builds successfully.

## Azure pipeline CA0055 fix (18 December 2026)

The Azure `VSBuild` task was forcing legacy FxCop analysis with `/p:RunCodeAnalysis=true`. FxCop could not identify the platform of the .NET 10 `Edubase.Common.dll` output and failed with `CA0055`. The build template now passes `/p:RunCodeAnalysis=false` for the solution packaging build. Compilation, packaging, tests and modern .NET analyzers remain enabled; deployment stages were not changed.

`Edubase.Common.csproj` and the full solution build succeed locally with analysis disabled. The only local warnings are the pre-existing AutoMapper 10.1.1 vulnerability warnings.

## Orphaned-code removal: BaseViewModel.cs / Permission.cs (18 December 2026)

Investigated why `Models/BaseViewModel.cs` (Web.UI) and `Security/Permissions/Permission.cs` (Services) were still `<Compile Remove>`-excluded after the earlier SDK-style conversion, and whether they were still needed.

- Both files had zero references, subclasses or callers anywhere in the solution (confirmed via `rg`). History shows they were already unused well before this migration; the compile exclusions were a byproduct of the Task 03 SDK-style conversion re-pinning the pre-conversion compiled set, not a build or compatibility requirement.
- **Deleted both files** and removed the now-pointless `<Compile Remove>` entries from `Edubase.Web.UI.csproj` and `Edubase.Services.csproj`.
- Full solution build succeeded. Full native unit-test run across all four test projects: **1408 passed, 0 failed, 0 skipped**.
- This resolves that item from the remaining-work list below. See the [Task 04 progress entry](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04-net10-application-migration/progress-details.md#orphaned-code-removal-baseviewmodelcs--permissioncs-2026-12-18) for full evidence. Task 04 remains open (Application Insights/admin log-viewer retirement, live distributed-cache/session verification, real SQL-backed journey verification and legacy `Web.config` cleanup are still outstanding); Task 05 remains correctly blocked. No deployment or pipeline work was performed.

## Development-stage progress check (18 December 2026)

A status review found three commits since the last documented update were not yet reflected here: `Migrated authentication` (8 December), `Various bug fixes` (17 December) and `Various bug fixes for downloads and bulk updates` (18 December). This section re-baselines development progress against current code — **deployment/CI pipeline work is explicitly out of scope and remains Task 05's**.

- The 8 December authentication commit closes out the SAML/authentication slice described in "Latest authentication implementation (7 December 2026)" below — it is now committed, not pending.
- The requested route/cleanup fixes are now complete: `GroupSearchController` and `GovernorSearchController` use one optional-default `{action=index}` route each, and unreachable `net48` references/packages plus `CopyRoslynFiles` were removed from the net10-only Web.UI project.
- Fresh post-fix validation: Web.UI build succeeded, Web.UI unit-test project build succeeded, and the full Web.UI suite passed **1050/1050** with no failures or skips. Services/Texuna/Common had previously passed **497/497** combined.
- **Development work is still not complete.** Remaining items are the unrelated Task 04 gates: ~~`BaseViewModel.cs`/`Permission.cs` compile exclusions~~ (resolved 18 December — see entry above), Application Insights export and admin log-viewer retirement, live distributed-cache/session verification, real SQL-backed homepage/journey verification, and legacy `Web.config` binding-redirect cleanup.
- See the full evidence in [Task 04's 18 December progress entry](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04-net10-application-migration/progress-details.md#unit-test-regression-and-dead-project-code-cleanup-2026-12-18). Task 04 remains open; Task 05 remains correctly blocked. This fix session changed code and progress documentation only; no deployment or pipeline work was performed.

## Latest authentication implementation (7 December 2026)

- Subsequent actual simulator exception confirmed incoming RSA-SHA1. User approved accepting it only in Development Simulator mode, restoring legacy compatibility; SecureAccess incoming minimum and all outgoing signatures remain SHA-256. Signature verification/correlation remain enforced and Simulator remains forbidden outside Development. Added real HTTPS valid/tampered SHA-1 regressions: **999 full Web.UI tests passed**, native UI build succeeded. README/mapping updated; actual hosted sign-in retry still required. This supersedes simulator SHA-256-only statements below; Task 04 open, Task 05 blocked, local settings/tracker untouched.
- Subsequent user-approved simplification: fixed external scheme to Saml2 and removed the unnecessary migration-only ExternalAuthenticationScheme key/property/validation. Existing local Development contents remain untouched; leftover values are ignored. Registration/challenge override regressions and base-template checks passed: 66 focused tests, **997 full Web.UI tests passed**, native UI build succeeded. See latest Task 04 progress for evidence; Task 04 remains open and Task 05 blocked.
- At user direction implemented Core SAML production/simulator wiring using MIT Sustainsys.Saml2.AspNetCore2 2.11.3 plus PKCS 10.0.14 servicing override. Explicit AuthenticationMode replaces owin:appStartup; base Disabled with root provider/callback/simulator placeholders. Simulator is Development-only. Account consumes a separate external cookie, preserves original claim/backend-role/landing logic and issues the application cookie; logout remains local-only. Legacy XML startup accessors removed. Earlier Account deferral statements are superseded for this implementation.
- Final native UI build succeeded. Full Web.UI suite: **996 passed, zero failed/skipped**, including 31 authentication/authorization cases, exact application/external cookie expiry-boundary tests and real isolated HTTPS signed-SAML success/signature/audience/expiry/correlation/replay/logout checks. Roles and SQL preferences are mocked in this isolated flow; no real-provider/browser/SQL/backend sign-in success is claimed. Existing warnings and other Task 04 gates remain; Task 05 stays blocked and tracker untouched. See latest Task 04 progress for details.
- Recommended SHA-256/correlated-response defaults deliberately do not enable legacy SHA-1/unsolicited assertions. Confirm any provider compatibility exception before relaxing these. Real IdP URLs/metadata/registered entity/ACS/callback/test accounts, hosted Data Protection key persistence and multi-instance request-state/replay behavior still need verification. README contains exact local/helper/hosted-simulator setup. appsettings.Development.json is now ignored/untracked at user direction and its local contents remain untouched.

## Status correction (3 December 2026)

Task 04 is incomplete: all non-deferred application migration coding and a locally running application, including appropriate placeholder JSON configuration and setup instructions, must be completed there. Task 05 must not progress until that gate is met. The historical Task 04 completion and Task 05 continuation statements below are superseded; retain their validation results as historical evidence only. See the updated [Task 04 review and next steps](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04-net10-application-migration/task.md#current-review-and-remaining-work-2026-12-03). No fresh build, test execution or runtime verification was performed for this correction.

## Latest implementation status (4 December 2026)

- Latest live follow-up: user confirmed backend lookup works following restoration of original claim-only sa_user_id semantics (anonymous header empty, not ANON). Subsequent missing EstablishmentsSearch Index view traced to absent Core Area metadata. Native Area attributes added to all 16 area controllers without changing URL templates; discovered MVC descriptors now resolve compiled search views in Establishments/Groups/Governors. Native UI build and 55 focused Razor/backend-activation/establishment-search tests passed. No full UI/live page-render claim; restart and retry locally. Task 04 open, Task 05 blocked, tracker and user Development settings untouched.
- Subsequent credential simplification: at user direction only TexunaApiUsername/TexunaApiPassword are supported for main-backend credentials; legacy api keys/object removed. Lookup/governor individual fallbacks preserved; acceptance XML password reader updated. Rename old Azure/user-secret/environment/acceptance credential keys before use. Native UI/AcceptanceTests builds and 57 targeted UI tests passed. User Development overrides untouched. This supersedes earlier credential-alias/precedence notes.
- Subsequent integration retirement: at user direction removed optional FB/FSCPD Basic auth settings/handling and the unused external Ofsted implementation/interface/registration/settings/dependency. Backend auth and backend-provided Ofsted links/ratings/feature flags remain. No Ofsted endpoint is needed to activate the controllers. Native UI build, 358 full Services tests and 127 targeted UI integration/controller/report-link tests passed. No full UI rerun claimed; existing Development overrides are untouched. See latest Task 04 progress; earlier external-Ofsted/optional-auth inventory is superseded.
- Subsequent configured-value correction: verified the supplied timeout/retry/session/feature/CSP values are the actual original .NET 4.8 Web.config values, not merely environment choices. Base JSON now restores governor 45, FB/FSCPD/Azure 2, original retry sequences, 59-minute session, true sen/suspended flags and exact original CSP. Runtime fallbacks are unchanged; base secret placeholders and user Development overrides are untouched. Native UI build and 38 focused parity/backend cases passed; all 13 checked values independently match original XML. This supersedes conflicting template-default/CSP/session rationale below. See the latest Task 04 progress section.
- Backend wiring now connects scoped main/lookup/governor clients and wrappers to the domain/controller graph, supporting helpers and all ten SQL-only repositories. Cache/blob consumers read host settings; hosted distributed session remains separate. Original backend timeout and individual address/credential fallback flexibility is restored; governor timeout 45 is a supported override, not the original 30-second fallback.
- Compared the supplied successful manual JSON: root AppSettings nesting is not this host's schema; credential aliases and canonical AzureMapsUrl are supported, source-IP/logging/dotted flags restored, reference environment-specific timeout/retry/feature/session/auth/CSP values are not blindly copied. See the [complete comparison](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/02.01-config-surface-mapping/configuration-mapping.md#comparison-with-the-supplied-manual-migration-json-4-december-2026). Local frontend commands remain buildDev/buildDevWatch; buildCi is production/CI.
- Native UI/Common test builds succeeded. Fresh passing tests: **945 UI, 123 Texuna, 359 Services and 6 focused Common cache cases**, zero failures/skips. Existing warnings and the AutoMapper pin remain; no package changes/suppressions.
- A real Development host completed trusted HTTPS download-progress polling through a loopback-only backend with synthetic basic auth and verified user/source-IP headers; exact response JSON, health **200** and HTTP redirect **307** passed. Both hosts were stopped. This demonstrates real host-to-wrapper-to-backend wiring, not actual development backend/SQL connectivity. SQL-backed homepage/About and representative full journeys remain unverified.
- Remaining Task 04 work includes non-deferred legacy Admin retirement, Application Insights provider/export and error-pipeline work, applicable hosted session, exclusion/adapter and SOAP/WSDL/file/route/serialization cleanup, actual SQL/backend/third-party/browser/contract verification and required warning gates. Existing Account/OData/acceptance deferrals remain scoped. Optional external maps/analytics origins still need approved CSP settings and browser checks.
- **Task 04 remains open; Task 05 remains blocked.** The manually repaired tracker remains untouched; no workflow state mutations, publishing, deployment or commits. See [current Task 04 evidence and next steps](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04-net10-application-migration/progress-details.md#backend-configuration-parity-and-wiring-2026-12-04).

## Previous implementation status (3 December 2026)

- Configuration follow-up: base JSON now includes backend API addresses/credentials and third-party public/API URLs, display names, timeouts/retries, cache settings and connection-string placeholders. Development JSON inherits these groups. Relevant services/public links read host configuration, with validated named backend clients and typed third-party registrations; README and configuration mapping document the complete inventory and explicit pending/retired surfaces. No credentials or real environment endpoints were copied.
- Fresh validation after that correction: native Web.UI build succeeded; **920 Web.UI tests and 359 Services tests passed**, with no failures/skips. A real host with blank SQL/backend addresses served trusted HTTPS health (200) and HTTP redirect (307), then was stopped. This is liveness/configuration evidence only, not working backend/SQL journeys. Remaining Texuna domain DI, non-deferred legacy configuration consumers and broader Task 04 runtime work remain.
- Standard Razor build/publish compilation is restored across the view surface without view exclusions. Shared imports/helpers, local Razor functions, asynchronous partials, notification component rendering and area view fallback have been ported.
- Before the configuration follow-up, Web.UI built successfully with **904 passing tests**, including 11 Razor/local-setup regression cases. Actual compiled About/layout/banner HTML renders in tests with the SQL banner repository mocked; this does not establish database connectivity.
- JSON files now contain empty configuration placeholders; local user-secrets, HTTPS and Development session setup are documented in README.md.
- A real Development host served HTTPS health/CSS/JavaScript with 200 responses and redirected HTTP to HTTPS with 307. **Live About and homepage still return 500 with intentionally blank SQL configuration.** About now reaches the SQL-backed notification component instead of failing view lookup. Approved development SQL/schema/data and the remaining Task 04 configuration/DI/runtime work are still required.
- **Task 04 remains open; Task 05 remains blocked.** The manually repaired tracker was preserved without workflow regeneration. Existing warnings and the agreed deferrals remain; no publishing, deployment or commit was performed in this slice.
- See [latest Task 04 implementation evidence](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04-net10-application-migration/progress-details.md#latest-implementation-evidence-2026-12-03).
- See [configuration completeness evidence](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04-net10-application-migration/progress-details.md#configuration-completeness-correction-2026-12-03) and [key mapping/defaults](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/02.01-config-surface-mapping/configuration-mapping.md#implemented-json-inventory-3-december-2026).

## Historical status (25 November 2026)

- Branch: `copilot/upgrade-dot-net-10`.
- This session continued an existing upgrade; it did not perform the whole migration from scratch.
- Solution projects inspected under `Web` target `net10.0`. Full solution build and Web UI unit tests pass.
- Local publishing, ZIP packaging, startup and static-asset checks pass.
- **The application is not release-ready.** Razor page rendering fails and database/integration journeys have not been verified.
- Task 04 is historically complete but its recheck exposed remaining migration gaps. Task 05 is in progress; Task 06 needs full validation.
- Existing session changes remain uncommitted. No production deployment, branch sync or Task 05 completion tag was performed.
- Only this standalone file was added for this handover; existing files were not modified.

## Working rules

Continue in Guided mode with manual commits. No production deployment. Obtain specific authorization for persistent pipeline changes and any non-production deployment. Preserve UI, authentication/session semantics, file outputs and Java backend contracts. Retain EF6 rather than introducing an ORM migration. Never copy credentials into source, documents, logs or chat.

The machine is shared. Do not terminate unrelated processes or broadly delete directories.

## Read before continuing

- [Scenario instructions and decisions](.github/upgrades/scenarios/dotnet-version-upgrade/scenario-instructions.md)
- [Task tracker](.github/upgrades/scenarios/dotnet-version-upgrade/tasks.md)
- [Upgrade plan and gates](.github/upgrades/scenarios/dotnet-version-upgrade/plan.md)
- [Task 04 recheck evidence](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04.06-cross-closure-validation-and-gates/progress-details.md)
- [Task 05 evidence and remaining gates](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/05-release-readiness/task.md)
- [Configuration mapping](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/02.01-config-surface-mapping/configuration-mapping.md)
- [Operational preparation and recovery gates](documentation/operations/deployment-architecture.md#net-10-release-preparation-and-recovery-gates)

Older records can be stale: Task 06's historical net48 test-reference failure predates the current successful build. Task 04 completion does not establish end-to-end parity.

## Changes made in this continuation

Review the uncommitted diff before committing or continuing. The following existing files were changed before this handover request:

| File | Change |
| --- | --- |
| [HomeController.cs](Web/Edubase.Web.UI/Controllers/HomeController.cs) | Removed unused constructor dependencies that blocked activation. News/blob dependencies moved to action-level `[FromServices]` injection. Homepage still queries SQL-backed news before rendering. |
| [CoreServiceRegistration.cs](Web/Edubase.Web.UI/App_Start/CoreServiceRegistration.cs) | Registered scoped SQL connection, `FrontEndDbContext` and SQL news repository. Configured EF6 `MicrosoftSqlDbConfiguration` and `Microsoft.Data.SqlClient` factory. Final registration code does not silently catch failures. Connection creation uses `IConfiguration`. |
| [SqlLaNameCodeRepository.cs](Web/Edubase.Web.UI/Controllers/Api/SqlLaNameCodeRepository.cs) | Uses `Microsoft.Data.SqlClient` and injected `IConfiguration`. Shared builder prefers `ConnectionStrings:FrontEndDatabase`; supports local `FrontEndDatabase` in `localdev` or hosted `SQLServer`/`SQLDatabase`. Missing settings now throw explicit errors. |
| [Web UI project](Web/Edubase.Web.UI/Edubase.Web.UI.csproj) | Added EF6 Microsoft SQL provider for net10, included all `public` assets in output/publish, and excluded legacy root/view IIS configuration from publish so the SDK generates ASP.NET Core hosting configuration. |
| [Program.cs](Web/Edubase.Web.UI/Program.cs) | Configured `public` as web root with `/public` URL prefix, preserving existing asset URLs. |
| [Web.Release.config](Web/Edubase.Web.UI/Web.Release.config) | Replaced Framework-era transform with an ASP.NET Core-compatible empty transform. Old transform failed because it expected missing IIS rewrite sections. HTTPS/HSTS remain middleware responsibilities. |
| [SQL configuration tests](Web/Edubase.Web.UIUnitTests/Controllers/Api/SqlLaNameCodeRepositoryTests.cs) | Added in-memory configuration tests for hosted/local settings, precedence and missing settings. This edit applied before a multi-file patch was denied at the CI template; test changes were retained. |
| [AcceptanceTests project](Web/Edubase.AcceptanceTests/Edubase.AcceptanceTests.csproj) | Excluded `obj`/`artifacts` from compile globs to prevent duplicate generated target-framework attributes. Project build passes; acceptance tests were not executed. |
| [Common project](Web/Edubase.Common/Edubase.Common.csproj) | Excluded generated C# under `obj`/`artifacts` after alternate-output experiments caused duplicate-source errors. Review necessity after targeted artifact cleanup. |
| [Task 04 progress](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/04.06-cross-closure-validation-and-gates/progress-details.md) | Recorded build/startup, process locks and provider investigations. |
| [Task 05 record](.github/upgrades/scenarios/dotnet-version-upgrade/tasks/05-release-readiness/task.md) | Recorded publishing fixes, validations and outstanding release gates. |
| [Task tracker](.github/upgrades/scenarios/dotnet-version-upgrade/tasks.md) | Added an explicit release-gate warning. |
| [Deployment architecture](documentation/operations/deployment-architecture.md) | Added local artifact preparation, non-production prerequisites and data-aware rollback/recovery gates. |

No CI/pipeline files were changed.

## Validation results

| Check | Observed result |
| --- | --- |
| Full solution Release build with alternate per-project output | Passed: 0 errors, 86 warnings. |
| Focused SQL configuration and Guidance tests | 19 passed, 0 failed. |
| Full Web UI unit suite | 893 passed, 0 failed. Earlier 887-test evidence predates the new SQL cases. |
| AcceptanceTests project build | Passed; not an acceptance-suite run. |
| `npm run buildCi` | Passed with 36 webpack warnings. |
| Release publish | Passed with existing dependency/compiler warnings. |
| Artifact inspection | Runtime files, JSON settings, generated ASP.NET Core IIS configuration, CSS/fonts and 33 JS bundles present. |
| Published and extracted ZIP startup | Host started; local validation hosts stopped afterwards. |
| `/health` | HTTP 200; liveness only, no SQL/backend/auth checks. |
| Main CSS | HTTP 200, 287929 bytes. |
| GOV.UK font | HTTP 200, 33382 bytes. |
| Main hashed JS bundle from extracted ZIP | HTTP 200, 191831 bytes. |
| `/about` | HTTP 500: view `About` not found. |
| `/` | HTTP 500: explicit missing SQL configuration. Earlier errors were missing DI, provider resolution and invalid SQL connection. |
| `git diff --check` | Passed. |

Local artifact: `Web\Edubase.Web.UI\bin\release-candidate.zip`, 18706458 bytes.
SHA-256: `99716AB14D937DD430733CA8385443DC4B53BDBAE61B270541068BB418CB9703`.
This ignored/local ZIP is not an approved release. Regenerate after changes; it may not exist in a fresh clone.

## Historical remaining-work recommendations (25 November 2026)

The latest 4 December status and Task 04 record above supersede these recommendations where Razor/backend wiring is now implemented. Task 05 release work must still wait for full Task 04 completion.

### 1. Restore Razor rendering (does not require SQL)

The Web UI project disables Razor build/publish compilation and source generation. Copying views alone does not make rendering work. Restore a supported ASP.NET Core view compilation/runtime path and fix actual errors, without placeholders or further exclusions hiding failures.

Verify `/about` and its layout/helpers/assets, then other pages and areas. Verify homepage rendering after SQL is available.

### 2. Investigate existing development configuration before requesting new credentials

A git-ignored `devsecrets.gias.config.alwaysignore` file exists locally at the repository root. It contains a populated `FrontEndDatabase` entry, but inspection did not establish conventional SQL server/database/authentication fields or usable connectivity. **Do not assume it contains working credentials.** No values were displayed or copied.

The ASP.NET Core host does not automatically load that legacy XML file. Investigate its intended format/loading mechanism and securely map approved settings into `IConfiguration`.

The modern SQL path accepts environment setting `ConnectionStrings__FrontEndDatabase`. Local or approved non-production SQL is sufficient; production access is unnecessary. Verify news queries and EF6 initialization/provider compatibility without destructive schema/startup changes.

Other legacy `ConfigurationManager` consumers remain for integrations, authentication, caching and view models. The SQL builder fix does not migrate all runtime settings.

### 3. Obtain authorization and update CI/deployment configuration

- [Azure build template](pipelines/template-build-and-test.yml): replace Framework-era VSBuild/Web Deploy packaging with SDK restore/build/test/publish and correct unit-test discovery.
- [Azure pipeline](azure-pipelines.yml): review legacy agent assumptions.
- [Deployment template](pipelines/template-deployment-stage.yml): consume a ZIP of publish-directory contents instead of a legacy Web Deploy package; preserve environment protections.
- [GitHub build workflow](.github/workflows/build-and-test.yml): replace .NET 6 selection and Framework test DLL paths.

The Azure build-template write was denied for lack of specific authorization. Subsequent Azure pipeline/deployment-template hunks were not attempted. The user was unavailable when approval/rehearsal details were requested. Obtain specific approval before retrying. Editing approval alone does not authorize pushing, pipeline execution or deployment.

### 4. Finish migration and contract checks

- Review Web UI exclusion `Models\BaseViewModel.cs`, Services exclusion `Security\Permissions\Permission.cs`, remaining net48-conditional project blocks, adapters and legacy packages.
- Verify authentication schemes, roles, sessions/cookies, antiforgery, filters, routing, serialization, logging/API recording and errors.
- Check `/service.wsdl`: the host maps NotFound while `HomeController` also declares a redirect route. Contract behavior is unverified.
- Verify Java backend/SOAP, file generation/polling/downloads, exports/reports and agreed browser/visual/accessibility journeys.
- Resolve required dependency/security/compiler warnings per the plan and prior user decisions. AutoMapper 10.1.1 was retained by prior decision; do not silently introduce licensing changes.
- Run all required unit/integration/acceptance suites. The latest full test result covers Web UI unit tests only.

### 5. Complete Task 05 rehearsal, then Task 06

Identify an approved non-production target and supply integration/sign-in/telemetry settings through approved secret mechanisms. Confirm Windows .NET 10 hosting/Hosting Bundle, downtime/session expectations, observability and abort criteria.

Retain the last known-good artifact with matching configuration/runtime. Have the database owner establish backward schema compatibility and treatment of post-cutover writes; code-only rollback may be unsafe. Rehearse deployment, representative journeys and recovery with deployment-owner acceptance.

Do not mark Task 05/06 complete while required gates are unavailable. No production cutover is authorized.

## Resume commands

Run from the repository root with Windows PowerShell paths. Check exit codes before continuing.

```powershell
git --no-pager branch --show-current
git --no-pager status --short
dotnet build .\Web\EdubaseWeb.sln -c Release -p:OutputPath=bin\release-readiness\
dotnet test .\Web\Edubase.Web.UIUnitTests\Edubase.Web.UIUnitTests.csproj -c Release -p:OutputPath=bin\release-readiness\ --no-build

# Run from Web\Edubase.Web.UI:
npm run buildCi

# Back at repository root; use an empty destination:
dotnet publish .\Web\Edubase.Web.UI\Edubase.Web.UI.csproj -c Release -p:OutputPath=bin\release-readiness\ -o .\Web\Edubase.Web.UI\bin\release-candidate-next
```

Restore frontend dependencies with `npm ci` if missing. Start the published DLL from its publish directory on a free loopback port. Stop only the validation host you started.

## Environment cautions

Default-output builds were blocked by running hosts holding DLLs. Historical PIDs are not safe termination targets. Alternate per-project `OutputPath` worked; globally shared `BaseIntermediateOutputPath` experiments caused asset collisions/duplicate sources and should not be repeated.

Some process termination and temporary/artifact cleanup attempts were denied. Leftovers may remain; inspect exact paths and seek necessary authorization. Final ZIP extraction scratch output was removed; published output/ZIP were retained. A later authorized health request passed, but this is not blanket network approval.

**Immediate next objective:** restore a real Razor-rendered page, then resolve existing development configuration and verify the SQL-backed homepage. Continue independent local work while waiting for specific CI/environment prerequisites.
