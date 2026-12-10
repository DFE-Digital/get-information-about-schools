using System.Globalization;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Establishments
{
    [Binding]
    [Scope(Feature = "Establishments")]
    internal sealed class EstablishmentsStepDefinitions
    {
        private readonly IUsers users;
        private readonly IGiasFrontEnd frontEnd;
        private User? user;
        private GiasPage? currentGiasPage;
        private GiasEstablishmentSearchPage? searchPage;
        private string? selectedSearchBy;
        private bool? openSchoolsOnly;
        private bool searchValueWasSet;

        public EstablishmentsStepDefinitions(IUsers users, IGiasFrontEnd frontEnd)
        {
            this.users = users;
            this.frontEnd = frontEnd;
        }

        [Given("the Gias user is of type {string}")]
        public async Task GivenTheGiasUserIsOfType(string userType)
        {
            user = userType switch
            {
                "Anonymous" => null,
                "Back Office" => await users.GetBackOfficeUser(),
                "IEBT" => await users.GetIEBTUser(),
                "Academies Operations and Strategy" => await users.GetAcademiesOperationsAndStrategyUser(),
                _ => throw new ArgumentException($"Unknown user type: {userType}.", nameof(userType))
            };

            if (user != null)
            {
                await frontEnd.SignIn(user);
            }
        }

        [Given("the Search By radio button {string} is selected")]
        public async Task GivenSearchByRadioButtonIsSelected(string searchBy)
        {
            searchPage = await frontEnd.OpenEstablishmentSearchPage();
            await searchPage.SelectSearchType(searchBy);
            selectedSearchBy = searchBy;
        }

        [Given("the value to search for is {string}")]
        public async Task GivenTheValueToSearchForIs(string value)
        {
            var searchType = selectedSearchBy
                ?? throw new InvalidOperationException("A search type must be selected before entering a search value.");
            var activeSearchPage = searchPage
                ?? throw new InvalidOperationException("The establishment search page is not open.");
            await activeSearchPage.SetSearchValue(searchType, value);
            searchValueWasSet = true;
        }

        [Given("Include Open Schools Only checkbox is {string}")]
        public async Task GivenIncludeOpenSchoolsOnlyCheckboxIs(string value)
        {
            openSchoolsOnly = value switch
            {
                "Checked" => true,
                "Unchecked" => false,
                _ => throw new ArgumentException($"Unknown Include Open Schools Only value: {value}.", nameof(value))
            };

            var searchType = selectedSearchBy
                ?? throw new InvalidOperationException("A search type must be selected before setting Include Open Schools Only.");
            var activeSearchPage = searchPage
                ?? throw new InvalidOperationException("The establishment search page is not open.");
            await activeSearchPage.SetOpenSchoolsOnly(searchType, openSchoolsOnly.Value);
        }

        [When("the Search button is clicked")]
        public async Task WhenTheSearchButtonIsClicked()
        {
            var searchType = selectedSearchBy
                ?? throw new InvalidOperationException("A search type must be selected before searching.");
            if (!searchValueWasSet)
            {
                throw new InvalidOperationException("A search value must be set before clicking Search.");
            }

            if (openSchoolsOnly == null)
            {
                throw new InvalidOperationException("Include Open Schools Only must be set before clicking Search.");
            }

            var activeSearchPage = searchPage
                ?? throw new InvalidOperationException("The establishment search page is not open.");
            currentGiasPage = await activeSearchPage.ClickSearchButton(searchType);
        }

        [Then("the search returns {int} matches")]
        public async Task ThenTheSearchReturnsMatches(int expectedMatches)
        {
            var actualMatches = currentGiasPage switch
            {
                GiasEstablishmentSearchResultsPage resultsPage => await resultsPage.GetResultCount(),
                GiasEstablishmentDetailsPage => 1,
                GiasEstablishmentSearchPage searchPage => await GetNoMatchCount(searchPage),
                _ => throw new InvalidOperationException(
                    $"Expected a search result page but the current page is {currentGiasPage?.GetType().Name ?? "not open"}.")
            };

            Assert.Equal(expectedMatches, actualMatches);
        }

        private static async Task<int> GetNoMatchCount(GiasEstablishmentSearchPage searchPage)
        {
            await Expect(searchPage.NotFoundIndicator).ToBeVisibleAsync();
            return 0;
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
