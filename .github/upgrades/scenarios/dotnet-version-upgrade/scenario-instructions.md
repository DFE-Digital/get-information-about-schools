# .NET 10 Upgrade

## Preferences
- **Flow Mode**: Guided
- **Target Framework**: net10.0
- **Assessment Scope**: Solution, Web\EdubaseWeb.sln, all included projects.
- **Current Stage Limit**: Upgrade options confirmed; generate plan for review. Implementation requires separate explicit approval.
- **Current Review Scope**: Review migration status, evidence, guidelines and next steps; do not start implementation during this review.
- **Task 04 Completion Gate**: Complete all migration coding changes except explicitly agreed deferrals, and demonstrate that the application launches and runs locally with documented prerequisites and placeholder appsettings.json/appsettings.Development.json configuration.
- **Task 05 Dependency**: Do not progress release readiness until Task 04 satisfies its completion gate; build, publish and liveness-only evidence is insufficient.

## Source Control
- **Source Branch**: main
- **Working Branch**: copilot/upgrade-dot-net-10
- **Commit Strategy**: Manual
- **Branch Sync**: Disabled
- **Tagging Policy**: Create a tag before implementation starts and another tag at completion of each implementation-plan task.

## Key Decisions Log
- 2026-12-07: User explicitly approved restoring incoming RSA-SHA1 compatibility only for Development Simulator mode after the actual simulator rejected SHA-256 minimum validation. SecureAccess retains SHA-256 minimum, outgoing signatures remain SHA-256, signature verification and response correlation remain enabled. This supersedes the earlier simulator SHA-256-only decision; no broader compatibility relaxation is authorized.
- 2026-12-07: User approved removing ExternalAuthenticationScheme configuration and fixing the sole external SAML scheme name to Saml2. Original .NET 4.8 did not read this setting; the earlier compatibility rationale was incorrect. Ignore any leftover external setting; do not modify populated local Development configuration.
- 2026-12-07: User authorized proceeding with authentication migration given the recommendations, asking questions where direction is required. Retain SAML, restore production and simulator paths through explicit configuration, preserve claim/role/landing-page/session semantics and application-only logout. Verify compatible library/licensing before adoption; do not silently enable SHA-1 or unsolicited assertions without confirming requirements. This supersedes the AccountController deferral for this implementation slice. Keep Task 04 open, Task 05 blocked, manual commits and the no-tracker-regeneration constraint.
- 2026-12-07: User explicitly requires appsettings.Development.json to be ignored. Remove the existing UI file from Git tracking while retaining its local contents; do not treat this file as a tracked placeholder template going forward. Base appsettings.json remains tracked and secret-free.
- 2026-12-04: User explicitly chose TexunaApiUsername/TexunaApiPassword as the only main-backend credential keys; remove api:Username/api:Password support and the JSON api object. This intentional rename supersedes alias/legacy-name preservation for these two keys. Update consumers, tests, acceptance settings reader and docs; existing Azure/user-secret legacy keys must be renamed by their owner, not silently migrated or retained as fallbacks.
- 2026-12-04: User decided to keep application settings at the JSON root to preserve existing flat Azure setting names with minimal migration changes. This supersedes the proposed AppSettings intermediate grouping and compatibility-mapping approach. Do not restructure application settings into AppSettings; retain separate Logging, ConnectionStrings and AllowedHosts configuration. Verify existing credential/connection-string mappings separately.
- 2026-12-04: User wants Azure configuration definitions to remain as close as possible to the .NET 4.8 deployment, avoiding unnecessary key renames. Before adopting an AppSettings JSON section, inspect existing deployment mappings and explicitly preserve existing flat Azure overrides through a bounded compatibility mapping if needed; default ASP.NET Core nested-key binding alone would require AppSettings__ prefixes. Discussed approach only, no restructuring/deployment change authorized.
- 2026-12-04: User prefers structured configuration rather than all application keys at root and proposes AppSettings as an intermediate grouping before designing service-specific sections. Discuss the approach before implementation; moving keys requires consistent updates to consumers, environment/user-secret/command-line overrides and tests while leaving framework Logging/ConnectionStrings/AllowedHosts sections at root. No configuration restructuring has yet been authorized or implemented.
- 2026-12-04: User authorized removal of optional financial-benchmarking/FSCPD basic auth and the unused external Ofsted service. Remove configuration, registrations, service/interface methods and obsolete tests together. Preserve main/lookup/governor backend authentication, backend-provided Ofsted report URLs and ratings/feature flags. Existing Development overrides and repaired tracker remain untouched.
- 2026-12-04: Authorized base-settings correction implemented and verified against original Web.config at 01f821e50 for all 13 checked keys, including unchanged status false and exact CSP. Native UI build and 38 focused parity/backend tests passed. Configured values are restored; missing/invalid-setting fallback logic and existing user Development connection-string overrides are unchanged. This supersedes the preceding pending-correction note and earlier template-default rationale.
- 2026-12-04: User explicitly authorized changing the disputed application settings to match the original .NET 4.8 configured values. Restore base JSON timeout/retry/session/feature/CSP parity, test exact values, keep secret placeholders and existing user Development overrides unchanged; Task 04 stays open and Task 05 blocked.
- 2026-12-04: User clarified that configuration values must match those configured in .NET 4.8. Verification of Web.config at original commit 01f821e50 confirms the supplied governor timeout 45, FB/FSCPD/Azure timeouts 2, retry intervals, session 00:59:00, enabled sen/suspended flags and broader CSP are original configured values. Preserve configured values, not missing/invalid-setting fallbacks or invented safe template defaults; retain empty secret placeholders. Earlier statements that these were merely manual-migration environment choices or that eight hours preserved existing session behavior were incorrect. Application-value corrections are still outstanding.
- 2026-12-04: User approved proceeding with Task 04 backend wiring, including original independent backend timeouts and lookup/governor address/credential fallback semantics. Compare the supplied successful manual .NET 10 settings with actual original/current consumers; do not blindly copy its AppSettings wrapper, credential renames, authentication values, feature defaults or CSP allowances. Preserve existing deferrals, secret-free templates, manual tracker repair and Task 05 hold.
- 2026-12-03: User clarified that the JSON configuration templates must cover backend API calls and third-party URLs/settings, not only SQL and map/telemetry keys. Reconcile the legacy configuration and active consumers, preserve safe defaults, use empty secret/environment placeholders, and distinguish implemented wiring from remaining Task 04 work.
- 2026-12-03: User approved proceeding with Task 04 Razor restoration and local rendering validation; preserve the manually repaired tracker and do not invoke workflow regeneration. Task 05 remains on hold.
- 2026-12-03: User clarified that Task 04 remains incomplete until all non-deferred coding and local application execution are complete, including appropriate placeholder JSON configuration; Task 05 must not progress before then. This supersedes the older Task 04/05 snapshot below.
- 2026-11-06: User confirmed .NET 10 solution-wide assessment, Guided mode, new upgrade-dotnet-10 branch from clean main, manual commits and disabled automatic branch sync.
- 2026-11-09: User prefers single-step deployment. Detailed cutover, downtime and rollback arrangements remain to be confirmed during planning.
- 2026-11-09: User authorised the planning stage only. Retain Guided mode and obtain approval before implementation.
- 2026-11-09: User confirmed the presented options with selective multi-targeting and selective temporary System.Web Adapters refinements. Confirmation authorises plan generation, not implementation.
- 2026-11-10: User renamed the working branch to copilot/upgrade-dot-net-10 (superseding the initial working branch name above) and committed assessment/planning work as 0fdcd8cb0. Verified the working tree was clean before recording this update. Commits remain manual; implementation still requires explicit approval.
- 2026-11-10: User approved implementation start with task 01 readiness/compatibility, requested branch tagging before implementation and after each task completion, reaffirmed Guided mode and manual commits, and prohibited production deployment.
- 2026-11-10: User confirmed SQL migration scope covers the ten feature-flagged data areas and will complete before .NET 10 implementation (no Azure Table Storage use expected for those areas). Logging/API recording are excluded from SQL migration; application logging direction is ILogger/Application Insights, while admin log viewer and API session recording destination remain unresolved.
- 2026-11-10: User decided to use Application Insights for both application logging and API session recordings, and to retire the current admin log viewer in the .NET 10 migration.
- 2026-11-10: User deferred the OData removal/preservation decision until deeper runtime verification is completed.
- 2026-11-10: User directed acceptance-test environment prerequisites to remain an explicit external blocker until valid secrets and environment access are provided.
- 2026-11-11: User agreed Task 03 should not perform FluentValidation 11.x behavioral MVC5 migration work; keep Task 03 structural and defer FluentValidation behavior migration to Task 04.
- 2026-11-11: User confirmed SQL replacement is expected to be complete in this branch and instructed enforcement of SQL-only wiring now, including removal of associated migration feature flags, while handling logging/API-recording path separately.
- 2026-11-11: User accepted replacing System.Device.Location usage as long as new functionality remains equivalent.
- 2026-11-11: User chose to expand Task 04.02 scope to resolve remaining Services-closure net10 warnings immediately (including package/security warning remediation).
- 2026-11-11: User evaluated non-licensed AutoMapper path and chose to keep AutoMapper at 10.1.1 for now (instead of moving to 14.x), given current net48 compatibility constraints.
- 2026-11-11: User requested adherence to the existing application's coding standards and style conventions, and asked for this preference to be explicitly captured in scenario instructions.
- 2026-11-11: User approved a host-foundation cut for 04.04: produce a runnable ASP.NET Core shell on net10 and temporarily exclude legacy MVC5/System.Web feature code from compile, then restore full feature parity in 04.05.
- 2026-11-11: User requested consistent line endings in edited/generated files to avoid Visual Studio normalization prompts; enforce repository-consistent endings for all future edits.
- 2026-11-11: User requested a pause; stop implementation activity until the user asks to continue.
- 2026-11-12: User asked the agent to take over implementation directly (instead of MAI-Code handoff/review loops) and to use medium-size migration slices for better efficiency.
- 2026-11-12: User chose to defer `AccountController` migration until explicit ASP.NET Core auth-scheme wiring is confirmed.
- 2026-11-12: User chose to close root-controller subtask with `AccountController` deferred and `AdminController` blocked, then proceed to Establishments area controllers.
- 2026-11-12: User requested a documentation-first handoff so another developer/Copilot session can resume with accurate state and tasks artifacts.

## Task 04/05 handover snapshot (2026-11-12)
- Migration status: application code migration is effectively complete for the current compile surface.
- Validation status:
  - `run_build` reports successful workspace build.
  - `Web/Edubase.Web.UIUnitTests` full suite passes (`887/887`) after compatibility/runtime fixes.
- Workflow status:
  - `04.06-cross-closure-validation-and-gates` has completion evidence in `tasks/04.06-cross-closure-validation-and-gates/progress-details.md`.
  - Next execution target is `05-release-readiness`.
  - `06-solution-validation` remains historically failed in tracker and should be re-opened/re-run after task 05 finalization.
- Remaining migration hygiene to track in release/readiness:
  - Non-test csproj compile excludes still present and should be reviewed before final closure:
    - `Web/Edubase.Web.UI/Edubase.Web.UI.csproj`: `Models\\BaseViewModel.cs`
    - `Web/Edubase.Services/Edubase.Services.csproj`: `Security\\Permissions\\Permission.cs`
- Operational constraint remains unchanged: no production deployment from this workflow without explicit user approval.
