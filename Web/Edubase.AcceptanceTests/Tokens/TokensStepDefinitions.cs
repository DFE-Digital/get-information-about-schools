using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Tokens;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using Reqnroll;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests
{
    /// <summary>
    /// Binds the steps of Tokens.feature to code. This class only describes *what* each step does
    /// and the state shared between steps; the *how* lives in small helper classes:
    /// <list type="bullet">
    /// <item><see cref="TokensBrowserSession"/> - starts/stops the browser and records traces.</item>
    /// <item><see cref="TokensBrowserSignIn"/> - signs the user in.</item>
    /// <item><see cref="EstablishmentSearchPage"/> - drives the search screen and filters.</item>
    /// <item><see cref="SavedFilterSetPanel"/> - saves and selects the saved filter set.</item>
    /// <item><see cref="SavedFilterTokenRestorer"/> - undoes the scenario's changes to the test account.</item>
    /// </list>
    /// Reqnroll creates one instance per scenario, so the fields below are per-scenario state.
    /// </summary>
    [Binding]
    [Scope(Feature = "Tokens")]
    internal class TokensStepDefinitions
    {
        private readonly ScenarioContext scenarioContext;
        private readonly IUsers users;
        private readonly Settings settings;

        private TokensBrowserSession? session;
        private TokensBrowserSignIn? signIn;
        private EstablishmentSearchPage? searchPage;
        private SavedFilterSetPanel? savedFilterSet;

        // State remembered between steps so later steps can compare against earlier ones.
        private string? originalSavedToken;                        // token held before the scenario; restored in teardown
        private string savedSearchToken = "";                      // token produced by saving the filter set
        private string[] selectedFilters = Array.Empty<string>();  // filters ticked when the set was saved
        private SearchSnapshot? originalResults;                   // results seen with those filters
        private bool savedFilterChanged;                           // true once we have altered the account's saved set

        public TokensStepDefinitions(ScenarioContext scenarioContext, IUsers users, Settings settings)
        {
            this.scenarioContext = scenarioContext;
            this.users = users;
            this.settings = settings;
        }

        // Each helper is only available once StartBrowser has run; these give a clear error if not.
        private IPage Page => session?.Page ?? throw new InvalidOperationException("The Tokens browser has not been started.");
        private TokensBrowserSignIn SignIn => signIn ?? throw new InvalidOperationException("The Tokens sign-in helper has not been configured.");
        private EstablishmentSearchPage SearchPage => searchPage ?? throw new InvalidOperationException("The Tokens browser has not been started.");
        private SavedFilterSetPanel SavedFilterSet => savedFilterSet ?? throw new InvalidOperationException("The Tokens browser has not been started.");

        // ---- Hooks -------------------------------------------------------------------------------

        [BeforeScenario]
        public async Task StartBrowser()
        {
            var user = await users.GetBackOfficeUser();

            session = new TokensBrowserSession(settings);
            await session.StartAsync();

            signIn = new TokensBrowserSignIn(settings, user);
            await signIn.ConfigureAsync(Page);

            searchPage = new EstablishmentSearchPage(Page);
            savedFilterSet = new SavedFilterSetPanel(Page);
        }

        [AfterScenario]
        public async Task CloseBrowser()
        {
            if (session == null)
                return;

            try
            {
                await session.StopTracingAsync(scenarioFailed: scenarioContext.TestError != null);

                if (savedFilterChanged && session.Context != null)
                    await new SavedFilterTokenRestorer(session.Context, Page, SignIn).RestoreAsync(originalSavedToken);
            }
            finally
            {
                await session.CloseAsync();
            }
        }

        // ---- Given -------------------------------------------------------------------------------

        [Given("that I am a logged-in GIAS user")]
        public async Task GivenThatIAmALogged_InGIASUser()
        {
            await SearchPage.OpenHomePageAsync();
            await SignIn.SignInAsync(Page);
        }

        [Given("I have applied one or more filters within GIAS")]
        public async Task GivenIHaveAppliedOneOrMoreFiltersWithinGIAS()
        {
            await SearchPage.OpenAllEstablishmentsAsync();
            originalSavedToken = await SearchPage.ReadSavedFilterTokenAsync();

            await SearchPage.ChooseOpenEstablishmentsAsync();
            await SearchPage.CheckFilterAsync("#option-select-phase-of-education", "Primary (all through included)");
            await SearchPage.CheckFilterAsync("#option-select-local-authority", "City of London");

            selectedFilters = await SearchPage.ReadSelectedFiltersAsync();
            Assert.NotEmpty(selectedFilters);
            originalResults = await SearchPage.ReadAllResultsAsync();
        }

        // ---- When --------------------------------------------------------------------------------

        [When("I save the selected filters as a filter set")]
        public async Task WhenISaveTheSelectedFiltersAsAFilterSet()
        {
            // Set before saving so teardown restores the account even if the save fails part-way.
            savedFilterChanged = true;
            savedSearchToken = await SavedFilterSet.SaveCurrentFiltersAsync();
        }

        [When("I log out of GIAS")]
        public async Task WhenILogOutOfGIAS()
        {
            await Page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true }).ClickAsync();
            await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true })).ToBeVisibleAsync();
            await Expect(Page.Locator("#logout-link")).ToHaveCountAsync(0);
        }

        [When("I subsequently log back into GIAS using the same user account")]
        public async Task WhenISubsequentlyLogBackIntoGIASUsingTheSameUserAccount()
        {
            await SignIn.SignInAsync(Page);
        }

        // ---- Then --------------------------------------------------------------------------------

        [Then("the system should remember my previously saved filter set")]
        public async Task ThenTheSystemShouldRememberMyPreviouslySavedFilterSet()
        {
            await Expect(Page.Locator("#search-results-establishments")).ToBeVisibleAsync();
            await SavedFilterSet.ExpectSavedSetSelectedAsync(savedSearchToken);
        }

        [Then("my saved filter set should be available for me to select and apply")]
        public async Task ThenMySavedFilterSetShouldBeAvailableForMeToSelectAndApply()
        {
            // Clear the filters first so that selecting the saved set is what brings them back.
            await SearchPage.ChooseAllEstablishmentsAsync();
            Assert.Empty(await SearchPage.ReadSelectedFiltersAsync());

            await SavedFilterSet.SelectSavedSetAsync(savedSearchToken);
            await SearchPage.ExpectAtLeastOneResultAsync();
        }

        [Then("the saved filter set should retain the filter criteria I previously selected")]
        public async Task ThenTheSavedFilterSetShouldRetainTheFilterCriteriaIPreviouslySelected()
        {
            Assert.Equal(selectedFilters, await SearchPage.ReadSelectedFiltersAsync());
            await Expect(Page.Locator("#sortby-selector")).ToHaveValueAsync("a");
        }

        [Then("applying the saved filter set should return the same filtering results.")]
        public async Task ThenApplyingTheSavedFilterSetShouldReturnTheSameFilteringResults_()
        {
            Assert.NotNull(originalResults);
            var reappliedResults = await SearchPage.ReadAllResultsAsync();
            Assert.Equal(originalResults.Total, reappliedResults.Total);
            Assert.Equal(originalResults.Urns, reappliedResults.Urns);
        }
    }
}
