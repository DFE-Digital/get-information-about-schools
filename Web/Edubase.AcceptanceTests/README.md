# Acceptance Tests

## Prerequisites
For running these tests Reqnroll must be installed. A running GIAS application is also
required with its backing services and a compatible authenticator simulator. The tests
do not start or seed the application; they assume that the data resources contain
required user and establishment data.

### Reqnroll
Ensure you have the Reqnroll extension installed in Visual Studio.

### Java back end
For the initial rollout the Acceptance Tests assume that the Java back end is running
and accessible in Azure. A local back-end will follow as soon as it can be verified.
Follow the instructions for setting up a local Java back end from the Wiki.

### SQL Server database
For the initial rollout the Acceptance Tests assume that the SQL Server database is
running and accessible in Azure. A local SQL Server instance will be created and
seeded as part of the Java back end installation, again, once it has all been verified.

### GIAS web application - *Edubase.Web.UI*
Ensure the Web UI configuration file `devsecrets.gias.config.alwaysignore` is correct by
copying a known working config file from another developer. This file should be placed
in the root folder - the same level as the `.git` folder. There are two configs available:

- one pointing to remote (Azure) services - `devsecrets.gias.config.remote.alwaysignore`-
- the other pointing to local services `devsecrets.gias.config.local.alwaysignore`.

These files should never be committed to GIT as they may contain secrets.

### Local Execution
For local execution, run `Web/LocalSetup.ps1` to prepare the local machine for local execution
including creating `devsecrets.gias.signing.pfx.alwaysignore` if it is missing and writing
local SAML metadata. The script also installs Azurite. Run `Web/StartLocalServices.ps1` thereafter
to start Azurite and leave that terminal open while the application is running.

Ensure the Web UI app is running and accessible, usually at `https://localhost:44309`.
The acceptance tests will use this URL to interact with the application. This usually
means opening a separate Visual Studio instance and starting up *Edubase.Web.UI*.

## Final Checklist
If runtime issues occur during the execution of acceptance tests check the following:
- Has the correct config file been copied to the root directory?
- Is the SQL Server database stated in the config file available?
- Is the Java back end stated in the config file available?
- Has `Web/LocalSetup.ps1` been run?
- Is Azurite running in a window started by `Web/StartLocalServices.ps1`?
- Is an instance of the Web app running locally?

## Features and scenarios
Start with [Establishments.feature](Establishments/Establishments.feature).
It describes behaviour in Gherkin, using the domain language of Users and Establishments.
The feature contains two Scenario Outlines: searches using Starship's name, URN, postcode,
local authority and all-establishment options, and searches using nonexistent names, URNs
or locations. Example rows cover Anonymous, Back Office, IEBT and Academies Operations
and Strategy users with both open-only and include-non-open scopes. The 40 Starship rows
assert configured result totals; the 24 nonexistent-search rows assert a total of zero.

[EstablishmentsOptimisedByUser.feature](Establishments/EstablishmentsOptimisedByUser.feature)
groups the same 40 Starship searches into four scenarios, one per user type. Its dedicated
[step definitions](Establishments/EstablishmentsOptimisedByUserStepDefinitions.cs) do not
reuse the original feature's bindings. Each authenticated scenario signs in once; the
anonymous scenario verifies an unsigned-in session without reserving a user. Each search
opens a fresh search form and explicitly selects its criteria in the same browser context.
The expected-count table corresponds to the criteria table by row order; mismatches
report the row and criteria, and test output records each search and its result count.
Scenarios retain independent browser contexts and user reservations, released even on
failure. Rows within a scenario intentionally share authentication and browser state;
a navigation failure stops the remaining rows in that scenario. The original feature
remains available for individual-case reporting; running both repeats the 40 checks.

[EstablishmentsOptimisedByUser2.feature](Establishments/EstablishmentsOptimisedByUser2.feature)
uses a single table per user containing search criteria and expected match counts together.
Its dedicated [step definitions](Establishments/EstablishmentsOptimisedByUser2StepDefinitions.cs)
are scoped only to `Establishment search results by user type` and do not call other
step definitions. The Given step validates and records the searches, the When step
performs them in order using the existing page objects, and the Then step checks every
recorded count against its own row's expectation. `Open Only` accepts `Yes` or `No`.
Each scenario keeps one isolated browser session and signs in at most once, with browser
and user cleanup on failure. Running all three establishment features repeats the same
40 Starship checks three times.

The shared test record is [The Starship Children's Centre](https://get-information-schools.service.gov.uk/Establishments/Establishment/Details/20001):

| Field | Value |
| --- | --- |
| URN | 20001 |
| Type | Children's centre |
| Status | Open |
| Address | Bar Hill Primary School, Gladeside, Bar Hill, Cambridgeshire, CB23 8DY |
| Postcode used for location search | CB23 8DY |
| Local authority in the configured acceptance environment | Barking and Dagenham |

The acceptance environment has obfuscated establishment data: its details page assigns
Starship to Barking and Dagenham, whereas the public record assigns it to Cambridgeshire.
The feature uses the environment's displayed local authority, not the public one. Keep
these values aligned with the target environment; the tests do not rewrite its data.
Name-search examples wait for the relevant autocomplete suggestion response before
submitting the search.

Each example compares the number of matches displayed by the search with its expected
count. Searches that open a single establishment directly count as one; nonexistent
searches verify the no-match indicator and count as zero. The broad-search expected totals
are specific to each user type and the configured acceptance-test dataset, so update them
if that dataset changes. The all-establishment examples have an empty search value because
that option requires no text input.

These tests make acceptance criteria executable against a running GIAS application.
They connect a readable description of a user's intent to the application's observable
behaviour, giving us regression checks across authentication and establishment retrieval.

The outlines keep authentication, search options, scopes and expected visibility in
Examples tables rather than repeating scenarios. Browser navigation, autocomplete and
pagination remain in page objects rather than in the feature file.

## From the feature to executable steps

The project targets .NET 10 and uses Reqnroll with xUnit. Reqnroll generates the
executable test glue in `Establishments.feature.cs` and connects the Gherkin steps
to methods marked with `[Given]`, `[When]` and `[Then]` in
[EstablishmentsStepDefinitions](Establishments/EstablishmentsStepDefinitions.cs).
Edit the feature and bindings, rather than the generated file.

For each scenario, the bindings perform these operations:

1. Sign in as the example's user, or retain the fresh anonymous session.
2. Open the search form and select the example's search option, value and open-schools-only setting.
3. Compare the displayed number of matches with the example's expected count.

The environment must already contain The Starship Children's Centre. The tests neither
create nor modify establishment data.

The bindings depend on interfaces supplied through constructor injection. They coordinate
the scenario and assert outcomes; the classes below them handle how those operations reach
GIAS.

## Domain operations and browser navigation

[IEstablishments](Establishments/IEstablishments.cs) exposes the domain operation
`FindEstablishment(string name)`.
Its implementation is [GiasFrontEndViaTheBrowser](GiasFrontEnd/GiasFrontEndViaTheBrowser.cs),
the same scenario-scoped instance used for `IGiasFrontEnd.SignIn`.
It opens the establishment search form, chooses name search, includes closed establishments,
fills the name and submits the form. GIAS may navigate directly to the details page for a
single result; otherwise it follows the exact-name result link. Named page objects make
both navigation paths explicit.

[GiasEstablishmentDetailsPage](GiasFrontEnd/Pages/GiasEstablishmentDetailsPage.cs) reads
the displayed `#establishment-name` and `#establishment-type` into the small
[Establishment](Establishments/Establishment.cs) model. No JSON endpoint or identifier
is used to retrieve the establishment. Only GIAS's explicit no-results message returns
an absent establishment; navigation, network and parsing errors fail the scenario.

## The GIAS session and sign-in

[IGiasFrontEnd](GiasFrontEnd/IGiasFrontEnd.cs) combines the HTTP operations of `IApi`
with `SignIn(User)`. [GiasFrontEndViaHttp](GiasFrontEnd/GiasFrontEndViaHttp.cs) delegates
sign-in to `ISignInAuthority`, which uses the shared GIAS session to:

1. GET the GIAS login route, retaining its cookies and redirect to the sign-in authority.
2. Create a SAML response locally or obtain one from the Azure simulator, retaining the relay state.
3. POST those values to GIAS at `/Saml2/Acs`.
4. Follow the external login callback and retain authentication cookies for subsequent requests.

The authority is selected by `UseLocalSignIn` in the shared configuration.
[SigninSimulatorOnLocalMachine](SigninAuthorities/SigninSimulatorOnLocalMachine.cs)
signs the response using the repository's local development certificate without contacting a sign-in server.
[SigninSimulatorInAzure](SigninAuthorities/SigninSimulatorInAzure.cs)
retrieves the Azure sign-in simulator's form, reads the request correlation values,
and posts a form containing the selected user's identity and SAML attributes. It returns
the generated SAML response to GIAS. Environment-specific simulator URLs and
descriptions are selected inside this class.

### Which application's HTML does a locator target?

`IPage` means a browser tab, not a fixed HTML document. `GiasFrontEndViaTheBrowser`
therefore calls its underlying Playwright object `BrowserTab` and keeps it private.
The named page objects share that tab; creating a page object does not open another tab
or navigate. Navigation occurs in methods such as `OpenHomePage`, `OpenToolsPage`,
`OpenFilterAsync` and `SubmitSignInToGias`.

| Page object | HTML it represents |
| --- | --- |
| `GiasHomePage` | GIAS home page (`/`) |
| `GiasEstablishmentSearchPage` | GIAS establishment search form (`/Search?SelectedTab=Establishments`) |
| `GiasEstablishmentSearchResultsPage` | GIAS results and saved-filter controls (`/Establishments/Search`) |
| `GiasEstablishmentDetailsPage` | GIAS establishment details page (`/Establishments/Establishment/Details/...`) |
| `GiasToolsPage` | GIAS Tools page (`/Tools`) |
| `GiasIndependentSchoolsActionDatesPage` | GIAS independent schools' action dates page (`/independent-schools`) |
| `AzureSignInSimulatorPage` | External DfE Sign-in Simulator form |
| `LocalSignInSimulatorPage` | Sign-in form generated by the test helper |

The GIAS page objects are in `GiasFrontEnd/Pages`, each in its own class-named file. `GiasNavigation` represents
the shared GIAS sign-in/sign-out links, not a separate page. The simulator page objects
are in `SigninAuthorities/Pages`; their controls are not GIAS Razor markup.

Keep one class per handwritten C# file in the acceptance-test project. Reqnroll-generated
`*.feature.cs` files are generator-owned and include nested fixture classes; do not edit them manually.

`AzureSignInSimulatorPage` owns the simulator's `AssertionModel_*` IDs, `.attribute-row`,
`input.attribute-type` and `input.attribute-value` selectors, including the
`azureSimulatorAttributeValueField` inside a row. Its `SubmitSignInToGias` method fills
the external form and submits it back to GIAS.
The HTTP sign-in implementation likewise names its external documents and form data
`azureSimulator...`; the `AssertionModel.*` form keys belong to the simulator.

`LocalSignInSimulatorPage.SubmitSignInToGias` submits the small HTML page generated by
`LocalSignInRoute.BuildLocalSimulatorPage`, not a GIAS Razor page. Its hidden
`SAMLResponse` and `RelayState` inputs are posted to the real GIAS `/Saml2/Acs` endpoint.
`User.SaUserId` is user data supplied to the simulator's attribute-value fields, not
the name of an HTML field.

The visible navigation flows are:

- Sign-in: GIAS page → Azure or local simulator → GIAS (via the `/Saml2/Acs` SAML endpoint).
- Filtering: establishment search form → establishment results, then in-page AJAX updates.
- Establishments: establishment search form → details for a single result, or search results → details via the exact-name link.
- LocalAuthorities: home → Tools → independent schools' action dates. Each link-following
  step replaces `CurrentGiasPage` with the destination page object.

[IUsers](Users/IUsers.cs) separates user selection from sign-in mechanics.
[UsersFromHardCodedValues](Users/UsersFromHardCodedValues.cs) currently supplies a
fixed back office test identity. These interfaces provide places to add other user
sources or sign-in implementations as the pattern expands.

## HTTP and HTML infrastructure

[HttpApi](Apis/HttpApi.cs) implements the shared `IApi` operations using `HttpClient`:
JSON GET, HTML GET and form POST. It checks for successful HTTP status codes before
deserialising JSON with Newtonsoft.Json or parsing HTML.

[HttpResponseMessageExtensions](Apis/HttpResponseMessageExtensions.cs) turns an HTTP
response into an AngleSharp HTML document, retaining its address, status and headers.
The sign-in code uses selectors against these documents to extract form values and tokens.

The browser scenarios use [GiasFrontEndViaTheBrowser](GiasFrontEnd/GiasFrontEndViaTheBrowser.cs),
which owns Playwright, its browser session, browser-based sign-in, establishment retrieval
and the saved-filter interactions against a separately running application.
The Tokens bindings receive `IGiasFrontEnd` and assert a transport-independent filter-state
snapshot, including the saved token, selected education phases and displayed result count.
The browser implementation waits for filter refreshes and successful persistence before
continuing. The scenario dependency scope closes the browser, including on failure.

The LocalAuthorities feature also reuses `GiasFrontEndViaTheBrowser`. Its Scenario Outline
has explicit BO and IEBT example rows, producing two independently reported tests that check the
Tools link, Administration heading, independent schools' next significant action dates
page, and its Continue, View predefined sets and Cancel controls. The existing SQL user
provider reserves an enabled, web-service-enabled user for each scenario: BO by the
`ROLE_BACKOFFICE` role, and IEBT by the `IEBT` group code (not the shared `ROLE_PRISM` role).
Each scenario owns one browser session and closes it and releases its user afterwards, including on failure.
The optional hard-coded user provider has no IEBT identity configured.

The User Preferences save, apply and delete scenarios use the same browser adapter through
`IGiasFrontEnd` and `IEstablishmentSearchResultsScreen`. They select a primary-education
filter, save it through the UI, select My saved filter set, and compare rendered establishment
URNs and selected criteria. Save and delete still verify the persisted token in the configured
storage implementation. Each scenario releases its test user and disposes its browser session.
The migration scenario remains a storage-to-storage check and does not launch a browser.

To run Establishments, Tokens, LocalAuthorities or User Preferences, install Chromium once after building the acceptance-test project:

```powershell
& .\Web\Edubase.AcceptanceTests\bin\Debug\net10.0\playwright.ps1 install chromium
```

## Wiring and scenario isolation

[DependencyInjection.CreateServices](DependencyInjection/DependencyInjection.cs) is
marked with Reqnroll's `[ScenarioDependencies]` attribute and assembles the implementations
for each scenario:

| Interface | Current implementation |
| --- | --- |
| `IUsers` | `UsersFromHardCodedValues` |
| `IEstablishments` | `GiasFrontEndViaTheBrowser` |
| `IGiasFrontEnd` | `GiasFrontEndViaTheBrowser` for Establishments, Tokens and User Preferences; `GiasFrontEndViaHttp` for other features (LocalAuthorities owns its browser adapter directly) |
| `ISignInAuthority` | `SigninSimulatorOnLocalMachine` or `SigninSimulatorInAzure`, selected by `UseLocalSignIn` |
| `IApi` for simulator requests | `HttpApi` using the named `AzureSignInSimulator` client |

GIAS receives a scenario-scoped `HttpClient`, handler and cookie container. This prevents a
signed-in scenario's GIAS session from leaking into another scenario through a pooled handler.
Automatic redirects are disabled so the sign-in implementation can explicitly process each
redirect. Simulator requests use a separate named client, also with automatic redirects
disabled.

The Establishments feature uses a fresh browser context for every example row. Anonymous
examples check the public UI rather than expecting the authenticated API's error. Searches
for nonexistent input expect zero matches. Signed-in examples release their reserved user
afterwards, including on failure; dependency disposal closes the browser.

## Running the examples

On start-up the Web app and the Acceptance Tests read `GiasFrontEndBaseAddress`, `Environment` and `UseLocalSignIn`
from the repository-root `devsecrets.gias.config.alwaysignore`. Before running, start GIAS - 
start up from a separate Visual Studio instance is normally the best approach as it can be
debugged when necessary. Ensure its required backing services and compatible simulator
authentication configuration, ensure its HTTPS certificate is trusted, and ensure the
configured test identity and establishment data are available.
The runner does not start or seed the application.

From a separate Visual Studio instance open Test Explorer and execute the Acceptance Tests
as required in the usual way. Establishments, Tokens, LocalAuthorities and User Preferences
UI scenarios launch headless Chromium against the running Web app.

The main scenario compares the exact establishment name and type shown above.
Changes to that environment's data can therefore cause failures
independently of application changes. To target another environment, update the shared
configuration and ensure the user, data and simulator configuration agree.

## Applying the pattern to more scenarios

Add new acceptance behaviours in Gherkin first, then implement thin bindings that call
domain operations and assert business outcomes. Reuse existing operations where appropriate;
add domain interfaces and adapters where a new capability needs them. Keep routes, payload
mapping, HTML selectors and authentication mechanics below the bindings, and register new
implementations in the scenario composition root.

As coverage grows, make data preconditions reliable and expected failure assertions specific.
Preserve scenario isolation and keep environment choices behind the infrastructure interfaces.
The aim of this first slice is to make that wider rollout consistent and maintainable; the
existing scenarios demonstrate the structure, while fuller behavioural coverage is still to
be added.
