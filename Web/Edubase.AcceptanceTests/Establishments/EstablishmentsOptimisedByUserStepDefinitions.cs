using System.Globalization;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Establishments
{
    [Binding]
    [Scope(Feature = "Establishments optimised by user")]
    internal sealed class EstablishmentsOptimisedByUserStepDefinitions
    {
        private readonly IUsers users;
        private readonly IGiasFrontEnd frontEnd;
        private readonly IAcceptanceTestLogger logger;
        private readonly List<(string Criteria, int Matches)> searchResults = new();
        private User? user;

        public EstablishmentsOptimisedByUserStepDefinitions(IUsers users, IGiasFrontEnd frontEnd, IAcceptanceTestLogger logger)
        {
            this.users = users;
            this.frontEnd = frontEnd;
            this.logger = logger;
        }

        [Given("I am logged in as a back office user")]
        public async Task GivenIAmLoggedInAsABackOfficeUser()
        {
            user = await users.GetBackOfficeUser();
            await frontEnd.SignIn(user);
        }

        [Given("I am logged in as an IEBT user")]
        public async Task GivenIAmLoggedInAsAnIebtUser()
        {
            user = await users.GetIEBTUser();
            await frontEnd.SignIn(user);
        }

        [Given("I am logged in as an Academies Operations and Strategy user")]
        public async Task GivenIAmLoggedInAsAnAcademiesUser()
        {
            user = await users.GetAcademiesOperationsAndStrategyUser();
            await frontEnd.SignIn(user);
        }

        [Given("I am an anonymous user")]
        public async Task GivenIAmAnAnonymousUser()
        {
            var homePage = await frontEnd.OpenHomePage();
            await Expect(homePage.Link("Sign in")).ToBeVisibleAsync();
            await Expect(homePage.Link("Sign out")).ToHaveCountAsync(0);
        }

        [When("I search for Establishments with the following criteria:")]
        public async Task WhenISearchForEstablishmentsWithTheFollowingCriteria(Table criteria)
        {
            Assert.Equal(new[] { "Search By", "Search Value", "Include Open Schools Only" }, criteria.Header);
            Assert.NotEmpty(criteria.Rows);
            searchResults.Clear();

            foreach (var row in criteria.Rows)
            {
                var searchBy = row["Search By"];
                var searchValue = row["Search Value"];
                var openOnly = row["Include Open Schools Only"] switch
                {
                    "Checked" => true,
                    "Unchecked" => false,
                    var value => throw new ArgumentException($"Unknown Include Open Schools Only value: {value}.", nameof(criteria))
                };
                var description = $"Search By='{searchBy}', Search Value='{searchValue}', Include Open Schools Only='{row["Include Open Schools Only"]}'";
                logger.LogInformation($"Search row {searchResults.Count + 1}: {description}.");

                var searchPage = await frontEnd.OpenEstablishmentSearchPage();
                await searchPage.SelectSearchType(searchBy);
                await searchPage.SetSearchValue(searchBy, searchValue);
                await searchPage.SetOpenSchoolsOnly(searchBy, openOnly);
                var resultPage = await searchPage.ClickSearchButton(searchBy);
                var matches = resultPage switch
                {
                    GiasEstablishmentSearchResultsPage resultsPage => await resultsPage.GetResultCount(),
                    GiasEstablishmentDetailsPage => 1,
                    GiasEstablishmentSearchPage noMatchPage => await GetNoMatchCount(noMatchPage),
                    _ => throw new InvalidOperationException($"Unexpected search result page: {resultPage.GetType().Name}.")
                };

                searchResults.Add((description, matches));
                logger.LogInformation($"Search row {searchResults.Count} returned {matches} matches.");
            }
        }

        [Then("I see the following number of matching Establishments for each criteria")]
        public void ThenISeeTheFollowingNumberOfMatchingEstablishments(Table expectedResults)
        {
            Assert.Equal(new[] { "Number Of Matches Expected" }, expectedResults.Header);
            Assert.NotEmpty(searchResults);
            Assert.Equal(searchResults.Count, expectedResults.RowCount);

            for (var index = 0; index < searchResults.Count; index++)
            {
                var expected = int.Parse(expectedResults.Rows[index]["Number Of Matches Expected"], CultureInfo.InvariantCulture);
                var actual = searchResults[index];
                Assert.True(expected == actual.Matches,
                    $"Search row {index + 1} ({actual.Criteria}): expected {expected} matches but found {actual.Matches}.");
            }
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
