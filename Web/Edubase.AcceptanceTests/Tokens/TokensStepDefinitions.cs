using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests
{
    [Binding]
    [Scope(Feature = "Tokens")]
    internal sealed class TokensStepDefinitions
    {
        private static readonly int[] educationPhaseIds = { 3 };

        private readonly IUsers users;
        private readonly IGiasFrontEnd frontEnd;
        private User? user;
        private GiasEstablishmentSearchResultsPage? searchResultsPage;
        private string savedToken = "";
        private string resultCount = "";

        public TokensStepDefinitions(IUsers users, IGiasFrontEnd frontEnd)
        {
            this.users = users;
            this.frontEnd = frontEnd;
        }

        private GiasEstablishmentSearchResultsPage SearchResultsPage => searchResultsPage
            ?? throw new InvalidOperationException("Apply the establishment search filters before interacting with the results.");

        [Given("that I am a logged-in GIAS user")]
        public async Task GivenThatIAmALogged_InGIASUser()
        {
            user = await users.GetBackOfficeUser();

            await frontEnd.SignIn(user);
        }

        [Given("I have applied one or more filters within GIAS")]
        public async Task GivenIHaveAppliedOneOrMoreFiltersWithinGIAS()
        {
            var searchPage = await frontEnd.OpenEstablishmentSearchPage();

            searchResultsPage = await searchPage.SearchAllEstablishments();
            savedToken = await searchResultsPage.FilterByEducationPhases(educationPhaseIds);
            resultCount = await searchResultsPage.ResultCount.InnerTextAsync();
        }

        [When("I save the selected filters as a filter set")]
        public async Task WhenISaveTheSelectedFiltersAsAFilterSet()
        {
            await SearchResultsPage.SaveFilterSet(savedToken);
        }

        [When("I log out of GIAS")]
        public async Task WhenILogOutOfGIAS()
        {
            await frontEnd.SignOut();
        }

        [When("I subsequently log back into GIAS using the same user account")]
        public async Task WhenISubsequentlyLogBackIntoGIASUsingTheSameUserAccount()
        {
            await frontEnd.SignIn(user!);
        }

        [Then("the system should remember my previously saved filter set")]
        public async Task ThenTheSystemShouldRememberMyPreviouslySavedFilterSet()
        {
            await SearchResultsPage.WaitForResults();

            await Expect(SearchResultsPage.TokenField).ToHaveValueAsync(savedToken);
            await Expect(SearchResultsPage.SavedFilterOption).ToBeCheckedAsync();
        }

        [Then("my saved filter set should be available for me to select and apply")]
        public async Task ThenMySavedFilterSetShouldBeAvailableForMeToSelectAndApply()
        {
            await SearchResultsPage.WaitForResults();

            await Expect(SearchResultsPage.SavedFilterOption).ToBeEnabledAsync();
        }

        [Then("the saved filter set should retain the filter criteria I previously selected")]
        public async Task ThenTheSavedFilterSetShouldRetainTheFilterCriteriaIPreviouslySelected()
        {
            await SearchResultsPage.WaitForResults();

            await SearchResultsPage.ExpectEducationPhasesSelected(educationPhaseIds);
        }

        [Then("applying the saved filter set should return the same filtering results.")]
        public async Task ThenApplyingTheSavedFilterSetShouldReturnTheSameFilteringResults_()
        {
            await SearchResultsPage.WaitForResults();

            await Expect(SearchResultsPage.ResultCount).ToHaveTextAsync(resultCount);
        }

        [AfterScenario]
        public async Task CloseSession()
        {
            try
            {
                await frontEnd.DisposeAsync();
            }
            finally
            {
                if (user != null)
                {
                    await users.RemoveUser(user);
                }
            }
        }
    }
}
