#  GIAS .NET Framework 4.8 → .NET 10 Migration Comparison

**Date:** 18 December 2026
**Reviewer:** GitHub Copilot Upgrade Agent (independent comparative review)
**Scope:** Compare the manual developer migration against the Copilot-generated migration, both benchmarked against the .NET Framework 4.8 baseline, and recommend which should become the base for future development.

---

## Checkouts reviewed (reproducibility record)

| Checkout | Role | Branch | HEAD commit | Working tree |
|---|---|---|---|---|
| `C:\git\get-information-about-schools` | 4.8 baseline (reference) | `main` | `66e842299f5b44945e45e72d23ea0cfb10fb3667` (2026-12-18) | 1 untracked file (`.github/workflows/build-docker-image.yml`), no modified tracked files |
| `C:\git\gias-dot-net-10` | Manual developer migration | `AP/dotnet-10-upgrade` | `58401a4bc47fdbe39e37e7af7ab4e780f2925425` (2026-12-18, merge from main) | clean |
| `C:\git\copilot` | Copilot-generated migration | `copilot/upgrade-dot-net-10` | `15fd63df1052db76a9c594020e8d6bf530026569` (2026-12-18) | clean (one untracked file, this report itself) |

No checkout was modified during this review. All builds/tests were run from disposable copies (`C:\temp\gias-manual-review`, `C:\temp\gias-copilot-review`), since deleted; a separate minimal repro project (`C:\temp\pipeline-order-repro`) was created and deleted to verify a specific ASP.NET Core middleware-ordering question.

---

## Recommendation

**Continue with the manual developer migration (`C:\git\gias-dot-net-10`) as the base for future development. Confidence: Medium.**

The manual choice is driven by one migration-specific, verified functional regression in the Copilot migration; once that regression is fixed, the evidence does not show a decisive overall superiority.

On functional parity, test pass rates, and build cleanliness the two migrations are **very close and both strong**: both preserve 100% of the baseline's projects, routes, controllers and external integrations by name; both build with 0 errors; both pass all available unit tests (manual: 1,533/1,533; Copilot: 1,566/1,566). Neither re-platformed the data layer off EF6, and neither is meaningfully "more complete" than the other at the inventory level.

The decision is driven by one migration-specific, verified functional finding rather than by overall polish:

1. **The Copilot migration has a confirmed functional regression**: two baseline `Web.config` settings (`EnableFriendlyErrorPage`, `Environment`) are read via `ConfigurationManager.AppSettings` in `Filters\ExceptionFilter.cs` and `Controllers\Api\SqlDataController.cs`, but `Web.config` is excluded from the publish output (`Edubase.Web.UI.csproj:629`, `CopyToPublishDirectory="Never"`) and was never re-homed into `appsettings.json`/`IConfiguration` like the rest of the settings were. At runtime these reads silently return defaults/null — friendly-error-page behaviour and environment-tagged logging are broken in a way that won't surface until someone notices the wrong error page or missing environment tag in logs. The manual migration does not have this defect; it migrated the equivalent settings into `appsettings.json` and reads them via `IConfiguration` consistently.

Separately, **both migrations retain the known AutoMapper 10.1.1 package debt** identified in the Copilot migration assessment as needing an upgrade to `16.3.0`. This is a shared release/security blocker and does not distinguish the candidates. The Copilot migration's codebase is not lower quality in general (its pipeline wiring, auth redesign, and orphaned-Autofac-validator identification were, if anything, as clean or cleaner than the manual migration's in several respects — see below) — but its configuration regression is concrete, verified, and currently unresolved.

**Is either migration ready to ship?** Not without further work. Both need the cleanup items below addressed, and — most importantly — **neither migration's EF6 data-access layer nor its full Reqnroll/Playwright acceptance-test suite was exercised against a live SQL Server / Texuna backend in this review** (explicitly out of scope per the "no live services" constraint). That is the largest unresolved risk for both, and before either ships, the acceptance-test suite must be run against a representative test environment.

### Overall design and code-quality verdict

There is no large design-quality gap. **The Copilot migration is marginally better designed/written overall**, based on the areas reviewed: its middleware pipeline follows the conventional ordering, it avoids the manual migration's identified sync-over-async `.Result` calls, and its authentication/error-handling pipeline is more consistently structured. It also provided a useful, systematic identification of obsolete migration remnants.

The manual migration has meaningful strengths: its configuration migration is more complete, it does not have the Copilot-specific `Web.config` regression, and its orphaned-code surface is smaller. Its unconventional endpoint-mapping order is a readability concern but was directly tested and is not an authorization defect. These differences are modest; after correcting the Copilot configuration regression and removing dead code in both, the Copilot migration would likely be the slightly stronger technical starting point, subject to acceptance and database verification.

---

## Side-by-side assessment

### Coverage of major baseline capabilities

| Capability | 4.8 baseline | Manual migration | Copilot migration |
|---|---|---|---|
| Solution/project structure (13 projects) | — | ✅ Preserved 1:1, all SDK-style `net10.0` | ✅ Preserved 1:1, all SDK-style `net10.0` |
| MVC areas: Establishments (7), Governors (7), Groups (3) | — | ✅ Preserved | ✅ Preserved |
| Root/API controllers (~28) | — | ✅ Preserved (+1 new `ErrorController`) | ✅ Preserved |
| Routing | `RouteConfig.cs` attribute routing, Web API `MapHttpAttributeRoutes` | ✅ Intentionally redesigned → ASP.NET Core attribute routing + `MapControllers()` | ✅ Intentionally redesigned → `CoreRouteConfig.cs` (`MapControllers()` + conventional default route) |
| Data access (EF6, `FrontEndDbContext`, 10 DbSets) | EF6 | ⚠️ Preserved as-is — **still EF6 on .NET 10**, not re-platformed to EF Core; dormant unused Azure-Table duplicate repos alongside the active SQL ones | ⚠️ Preserved as-is — **still EF6 on .NET 10**, not re-platformed to EF Core |
| Azure Table Storage (logging/API recorder) | Used | ✅ Preserved | ✅ Preserved |
| Texuna API client (all domain services) | Full | ✅ Preserved, transport redesigned to named `IHttpClientFactory` | ✅ Preserved |
| Azure Maps / OS Places | Used | ✅ Preserved | ✅ Preserved |
| External lookup (FB/FSCP/Ofsted) | Used | ⚠️ Partial — no standalone `OfstedService`; apparently folded into `ILookupService` (unconfirmed against baseline behaviour, flagged for explicit check) | ✅ Preserved (baseline's "Ofsted" naming appears to be pre-existing drift vs `IFSCPDService`, not a migration loss — needs same confirmation) |
| Companies House | Used | ✅ Preserved | ✅ Preserved |
| Blob/Table storage, Redis | Used | ✅ Preserved | ✅ Preserved |
| Auth (OWIN/Katana + Sustainsys SAML2) | Used | ✅ Intentionally redesigned → ASP.NET Core auth schemes + `Sustainsys.Saml2.AspNetCore2` | ✅ Intentionally redesigned → same package, equivalent approach |
| Custom role authorisation | `EdubaseAuthorize`/`MvcAuthorizeRoles`/`HttpAuthorizeRoles` | ✅ Preserved, `AuthorizedRoles.cs` unchanged, attribute now derives from Core `AuthorizeAttribute` | ✅ Preserved, consolidated into `AuthorizeRolesAttribute.cs`, used on ~19 controllers |
| FluentValidation | MVC integration | ✅ Preserved via `FluentValidationPageFilter` | ⚠️ Partial — validators invoked by direct `new XValidator()` in controllers; a parallel Autofac-based validation wiring (`AutofacValidationModule`/`AutofacValidatorFactory`) exists but **no Autofac container is ever built**, so it is dead code riding on a transitive dependency |
| Global error handling | `Application_Error` | ✅ Redesigned → `UseExceptionHandler`/`UseStatusCodePagesWithReExecute` + `ErrorController`, filters adapted | ✅ Redesigned → `UseExceptionHandler` + filters preserved — **but** `EnableFriendlyErrorPage`/`Environment` settings behind this are silently broken (see Recommendation) |
| Config (Web.config → appsettings.json) | Web.config | ✅ Migrated, shape preserved | ⚠️ Mostly migrated — two settings still read from an excluded Web.config (regression, see above) |
| Unit test projects (6, baseline names) | 6 projects | ✅ All 6 present, **1,533/1,533 passing** | ✅ All 6 present, **1,566/1,566 passing** |
| Acceptance tests (Reqnroll/Playwright) | Already net10.0 in baseline | ⚪ Unverified — requires live app/DB/Playwright, out of scope | ⚪ Unverified — requires live app/DB/Texuna backend/SAML simulator, out of scope |
| Build | — | ✅ `dotnet build` succeeds, 0 errors, 323 warnings | ✅ `dotnet build` succeeds, 0 errors, 135 warnings |
| CI/CD definitions present | — | ⚠️ Present, with a stale `.NET 6` pinned workflow left over | ⚠️ Present, with deliberate/documented `RunCodeAnalysis=false` workaround |

**Legend:** ✅ preserved/intentionally changed with no material gap found · ⚠️ partial/needs attention · ⚪ unverified (out of this review's scope) · ❌ missing (none found in either migration at this level)

### Architecture, quality, deployment readiness

| Dimension | Manual migration | Copilot migration |
|---|---|---|
| Hosting model | Minimal hosting (`Program.cs`, no `Startup.cs`) | Minimal hosting (`Program.cs`, no `Startup.cs`) |
| DI container | Built-in `IServiceCollection` only | Built-in `IServiceCollection` only (Autofac present only as orphaned transitive dependency — see findings) |
| Middleware pipeline | `UseRouting → UseSession → MapControllers → UseAuthentication → UseAuthorization` — unconventional ordering, **verified safe** by direct repro (see Finding 3) | `UseExceptionHandler → UseHsts → CSP → UseRouting → SAML-failure middleware → UseAuthentication → UseAuthorization → UseSession → MapControllers` — conventional, documented order |
| Nullable reference types | Not enabled in any production project | Not enabled in any production project (disabled explicitly in one test project) |
| Async hygiene | A few sync-over-async `.Result` call sites found (`GovernorsGridViewModelFactory.cs:42-43`, `GovernorController.cs:1076-1077`, `ToolsController.cs:323`) | No `.Result`/`.Wait()` found in areas inspected |
| Known-vulnerable packages | `AutoMapper 10.1.1` retained in `Edubase.Common.csproj`; not upgraded | `AutoMapper 10.1.1` retained in `Edubase.Common.csproj`; not upgraded; flagged in the migration assessment as needing upgrade to 16.3.0 |
| Dead/orphaned code | Orphaned `TexunaApiNotImplementedException` (defined, never thrown); dormant duplicate Azure-Table repositories alongside active SQL ones | Orphaned `RouteConfig.cs`/`FilterConfig.cs` wrapper classes (zero callers); dead `Glimpse` remnants; dead Autofac validation subsystem (2 files, unused, FluentValidation API now obsolete `CS0618`); 43.9 KB `Web.config` mostly dead at runtime |
| Observability | OpenTelemetry/Azure Monitor wiring present but commented out | Not assessed in equal depth — no equivalent finding surfaced |
| CI/CD | GitHub Actions (net10 Docker build, good) + a stale `build-and-test.yml` still pinned to `.NET 6.0.x`; Azure Pipelines comment stale re: "legacy .NET Framework projects" | Azure Pipelines with full environment-stage pipeline (Dev/Test/PreProd/Prod); `RunCodeAnalysis=false` is a deliberate, documented workaround for `CA0055`, not an oversight |
| Containerisation | `Dockerfile` present, net10-based, references a **preview** VS container-tooling package (`1.24.2-preview.1`) | No Dockerfile — deployment model is Azure App Service slots via Azure Pipelines, consistent with baseline |
| Test totals | 1,533/1,533 unit tests pass | 1,566/1,566 unit tests pass |

---

## Prioritised findings

### Finding 1 — Copilot migration: `EnableFriendlyErrorPage`/`Environment` settings silently broken (functional regression)
- **4.8 baseline:** `Web.config` `<appSettings>` keys `EnableFriendlyErrorPage` and `Environment` are read via `ConfigurationManager.AppSettings` and genuinely drive error-page behaviour and environment-tagged logging.
- **Manual migration:** equivalent settings migrated into `appsettings.json`, read via `IConfiguration` consistently across the app.
- **Copilot migration:** `Filters\ExceptionFilter.cs` (lines 21, 71, 97) and `Controllers\Api\SqlDataController.cs:40` still call `System.Configuration.ConfigurationManager.AppSettings[...]`, but `Web.config` is explicitly excluded from the publish output (`Edubase.Web.UI.csproj:629`, `CopyToPublishDirectory="Never"`) and ASP.NET Core does not project `Web.config` into `IConfiguration` automatically. At runtime, `ConfigurationManager.AppSettings` is empty — `EnableFriendlyErrorPage` falls back to its hardcoded default and `Environment` will always be `null` in logs.
- **Impact:** silent, low-visibility defect — the app won't crash, but environment-dependent error-page behaviour and log tagging are wrong in every deployed environment.
- **How verified:** direct source inspection (file:line above) + confirmed `Web.config` absent from the disposable build's `bin\net10.0` output.
- **Status:** observed behaviour (code paths exist and will execute) + conclusion from source inspection (not exercised at runtime in this review, since that needs a deployed instance per environment).

### Finding 2 — Both migrations: AutoMapper security debt remains unresolved
- **4.8 baseline:** the baseline predates the migration comparison and is not used as the decision point for this package.
- **Manual migration:** `Web\Edubase.Common\Edubase.Common.csproj` still references `AutoMapper 10.1.1`; the web UI and UI test projects use the corresponding 12.0.1 integration/package references, but the shared `Edubase.Common` dependency was not upgraded.
- **Copilot migration:** `Web\Edubase.Common\Edubase.Common.csproj` still references `AutoMapper 10.1.1`; its assessment identifies the upgrade to `16.3.0` as required for the known vulnerability. It was not upgraded.
- **Impact:** known security/package debt remains in both candidates. This is a release concern and a required follow-up, but it does not support choosing one migration over the other.
- **How verified:** direct inspection of both migration project files and the Copilot migration assessment.
- **Status:** observed in both migrations; shared finding, not a comparative differentiator.

### Finding 3 — Manual migration: unconventional middleware ordering — verified NOT a vulnerability
- **Manual migration:** `Program.cs` registers `UseRouting() → UseSession() → MapControllers() → UseAuthentication() → UseAuthorization()`. This superficially looks like endpoints could execute before authentication/authorization run — the documented ASP.NET Core recommendation is to place `UseAuthentication`/`UseAuthorization` before any `Map...()` calls.
- **How verified:** I built and ran a minimal, disposable ASP.NET Core 10 repro project (`C:\temp\pipeline-order-repro`, deleted after use) with the identical ordering and an `[Authorize]`-protected controller plus an authentication handler that never authenticates. An anonymous request to the protected endpoint returned **HTTP 401 Unauthorized**, confirming ASP.NET Core's minimal-hosting model appends the endpoint-dispatch middleware at the end of the pipeline regardless of where `Map...()` is called, as long as no explicit `UseEndpoints()` is used.
- **Impact:** none — this is a readability/convention nit (worth tidying for future-maintainer clarity), not a security defect. Downgraded from the initial sub-review's "needs verification" flag.
- **Status:** directly verified by experiment.

### Finding 4 — Both migrations: EF6 retained, not re-platformed to EF Core
- **4.8 baseline:** EF6 (`FrontEndDbContext` + others).
- **Both migrations:** `EntityFramework 6.5.1/6.5.2` retained, running on `net10.0` via `Microsoft.Data.SqlClient` as the ADO.NET provider. All 10 baseline `DbSet`s preserved in both.
- **Impact:** this is consistent, intentional scope-limiting in both migrations (a TFM-only migration, not a full re-platform) — not a regression, but a shared piece of technical debt that will need addressing eventually (EF6 is out of active development and has only limited .NET 10 compatibility support).
- **How verified:** direct source/csproj inspection in both checkouts.
- **Status:** observed, consistent across both.

### Finding 5 — Manual migration: a few sync-over-async `.Result` call sites
- **Manual migration:** `GovernorsGridViewModelFactory.cs:42-43`, `GovernorController.cs:1076-1077`, `ToolsController.cs:323` call `.Result` on a `Task`.
- **Copilot migration:** none found in the areas inspected.
- **Impact:** lower deadlock risk than classic ASP.NET MVC (no `SynchronizationContext` to capture), but still a thread-pool-starvation anti-pattern under load; worth fixing opportunistically.
- **How verified:** direct grep/read of the cited files.
- **Status:** observed in source.

### Finding 6 — Both migrations: dead/orphaned code that should be removed
- **Manual migration:** orphaned `TexunaApiNotImplementedException` type (defined, never thrown/referenced) — `Edubase.Services\Exceptions\TexunaApiNotImplementedException.cs:9`; dormant, never-registered Azure-Table-storage repository duplicates sitting alongside the active SQL repositories.
- **Copilot migration:** orphaned `App_Start\RouteConfig.cs`/`FilterConfig.cs` wrapper classes with zero callers anywhere in the solution; dead `Glimpse\CurrentUserApiTraceTab.cs` (`#if NET48` branch unreachable, `#else` stub unreferenced) and `GlimpseSecurityPolicy.cs` (entirely commented-out body, pre-existing from the 4.8 era); the Autofac validation subsystem described in Finding 2's sibling note (`Validation\AutofacValidationModule.cs`, `Validation\AutofacValidatorFactory.cs`) — registers 17 validators into a container that is never built, riding on a transitive-only Autofac dependency; a largely-dead 43.9 KB `Web.config` (excluded from publish except its IIS `<system.webServer>` section).
- **Impact:** maintainability/clarity debt in both; the Copilot migration's orphaned-code surface is somewhat larger and includes one item (the dead Autofac validator subsystem) that could break silently if the transitive Autofac dependency is ever removed.
- **How verified:** grep for callers/references in both checkouts; `dotnet list package --include-transitive` confirmed Autofac's transitive-only status in the Copilot migration.
- **Status:** observed in source, both migrations.

### Finding 7 — Both migrations: stale/inconsistent CI artifacts (excluded from scoring; included only as a cleanup note)
- **Manual migration:** `.github\workflows\build-and-test.yml:19` still pins `DOTNET_VERSION: '6.0.x'`, inconsistent with the net10 migration; Node.js pinned to 18 in the pipeline vs Node 26 in the `Dockerfile`.
- **Copilot migration:** `RunCodeAnalysis=false` is a deliberate, documented workaround for the legacy FxCop `CA0055` issue (matches this session's own prior fix) — not an oversight.
- **Impact:** low — deployment-pipeline scope, so it does not affect the recommendation.

---

## Improvements worth cross-pollinating

1. **Port into the manual migration: the Copilot migration's orphaned-code discipline pattern.** The Copilot review surfaced and named every dead/orphaned subsystem precisely (dead `RouteConfig`/`FilterConfig` wrappers, dead Autofac validator module, dead Glimpse remnants). The manual migration has its own, smaller set of equivalent orphaned items (Finding 6) that should be removed using the same scrutiny — specifically the orphaned `TexunaApiNotImplementedException` type and the dormant Azure-Table repository duplicates. **Effort:** small (delete ~3-5 files/classes, confirm no references, rebuild/retest). **Verification:** rebuild + full unit-test run (expect unchanged 1,533/1,533 pass count), grep to confirm zero remaining references.

2. **Port into the manual migration: double-check the `OfstedService`/external-lookup folding.** The Copilot review traced the baseline's "Ofsted" naming to `IFSCPDService` and judged it pre-existing drift rather than a migration loss; the manual migration review flagged the same absence but did not reach the same conclusion. Before relying on the manual migration, perform the same side-by-side trace (compare `ILookupService`/`CachedLookupService` call sites in the manual migration against `FBService.cs`/`FSCPService.cs` usage in both baseline and Copilot migration) to confirm no functional gap. **Effort:** small (read-only trace, ~30 min). **Verification:** confirm the same external endpoints are called with the same parameters in both migrations.

3. **The Copilot migration's consistency improvements are worth considering after functional fixes.** Its conventional middleware ordering and cleaner async usage are marginal design improvements, but neither requires wholesale porting. Apply them selectively to the chosen base, preserve the manual migration's stronger configuration approach, and remove obsolete code in both.

---

## Release blockers and highest-priority fixes for the recommended migration (manual, `gias-dot-net-10`)

1. **Resolve the AutoMapper 10.1.1 security/package debt in both migrations** (or, after selecting the manual migration, in the selected codebase) and run the relevant unit/integration tests to verify mapping compatibility.
2. **Run the Reqnroll/Playwright acceptance-test suite against a real test environment (SQL Server + Texuna backend).** This is the single largest unverified risk for either migration and was explicitly out of scope for this review (no live services). This must happen before any release decision is finalised.
3. **Remove the two dead-code items identified in Finding 6** (orphaned `TexunaApiNotImplementedException`, dormant Azure-Table repository duplicates) — low effort, improves clarity, no functional risk.
4. **Confirm the Ofsted/external-lookup parity question** (cross-pollination item 2 above) before sign-off, since it's the one area where baseline capability tracing produced an "unconfirmed" rather than "verified preserved" result.
5. **Fix the three sync-over-async `.Result` call sites** (Finding 5) — low effort, removes a thread-pool-starvation risk under load.
6. **Decide on EF6 vs EF Core** (Finding 4) — not a blocker for this release, but should be an explicit, tracked decision (continue on EF6 with its .NET 10 compatibility caveats, or plan a follow-up re-platform) rather than an implicit carry-over.
7. **Fix the stale `.NET 6`-pinned GitHub Actions workflow** (`build-and-test.yml:19`) — cosmetic/pipeline hygiene, low priority, included for completeness even though deployment-pipeline work was otherwise excluded from this review's scope.
8. **Review the `MSB3245` unresolved legacy-assembly-reference warnings** (`System.Net.Http.WebRequest`, `System.Data.OracleClient`, `System.ServiceModel`) in `Edubase.Services.csproj`/`Edubase.Web.UI.csproj` — currently harmless (build succeeds) but should be pruned if genuinely unused, to avoid confusion later.

### Unresolved checks that could change this recommendation
- Acceptance-test results against a live test environment, for both migrations, are entirely unverified. If the manual migration fails acceptance tests that the Copilot migration passes (or vice versa), that would be a stronger signal than anything in this report and should be weighted accordingly.
- Neither migration's EF6-on-.NET-10 data layer was exercised against a real database connection in this review (build/unit-test only) — a smoke test against a real SQL Server instance for both migrations would add confidence.
- The `Ofsted`/external-lookup parity question (Finding/item 2 above) remains open for both migrations and should be resolved before final sign-off.
