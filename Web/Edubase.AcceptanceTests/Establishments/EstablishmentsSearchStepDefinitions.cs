using System.Globalization;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Establishments
{
    [Binding]
    [Scope(Feature = "Establishment search results by user type")]
    internal sealed class EstablishmentsSearchStepDefinitions
    {
        private readonly IUsers users;
        private readonly IGiasFrontEnd frontEnd;
        private readonly IAcceptanceTestLogger logger;
        private readonly List<(string SearchBy, string Value, bool OpenOnly, int Expected)> searches = new();
        private readonly List<int> matchCounts = new();
        private User? user;

        public EstablishmentsSearchStepDefinitions(IUsers users, IGiasFrontEnd frontEnd, IAcceptanceTestLogger logger)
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

        [Given("the following establishment searches are defined:")]
        public void GivenTheFollowingEstablishmentSearchesAreDefined(Table table)
        {
            Assert.Equal(new[] { "Search By", "Search Value", "Include Open Schools Only", "Expected Matches" }, table.Header);
            Assert.NotEmpty(table.Rows);
            searches.Clear();
            matchCounts.Clear();

            foreach (var row in table.Rows)
            {
                var searchBy = row["Search By"] switch
                {
                    "Name" => "name",
                    "URN" => "URN",
                    "Location" => "location",
                    "Local Authority" => "local authority",
                    "All Establishments" => "all establishments",
                    var value => throw new ArgumentException($"Unknown Search By value: {value}.", nameof(table))
                };
                var openOnly = row["Include Open Schools Only"] switch
                {
                    "Yes" => true,
                    "No" => false,
                    var value => throw new ArgumentException($"Unknown Include Open Schools Only value: {value}.", nameof(table))
                };
                var expected = int.Parse(row["Expected Matches"], NumberStyles.None, CultureInfo.InvariantCulture);
                searches.Add((searchBy, row["Search Value"], openOnly, expected));
            }
        }

        [When("I perform each search")]
        public async Task WhenIPerformEachSearch()
        {
            Assert.NotEmpty(searches);
            matchCounts.Clear();

            foreach (var search in searches)
            {
                logger.LogInformation($"Search row {matchCounts.Count + 1}: Search By='{search.SearchBy}', Search Value='{search.Value}', Include Open Schools Only={search.OpenOnly}.");
                var searchPage = await frontEnd.OpenEstablishmentSearchPage();
                await searchPage.SelectSearchType(search.SearchBy);
                await searchPage.SetSearchValue(search.SearchBy, search.Value);
                await searchPage.SetOpenSchoolsOnly(search.SearchBy, search.OpenOnly);
                var resultPage = await searchPage.ClickSearchButton(search.SearchBy);
                var matches = resultPage switch
                {
                    GiasEstablishmentSearchResultsPage resultsPage => await resultsPage.GetResultCount(),
                    GiasEstablishmentDetailsPage => 1,
                    GiasEstablishmentSearchPage noMatchPage => await GetNoMatchCount(noMatchPage),
                    _ => throw new InvalidOperationException($"Unexpected search result page: {resultPage.GetType().Name}.")
                };

                matchCounts.Add(matches);
                logger.LogInformation($"Search row {matchCounts.Count} returned {matches} matches; expected {search.Expected}.");
            }
        }

        [Then("each search should return the expected number of establishments")]
        public void ThenEachSearchShouldReturnTheExpectedNumberOfEstablishments()
        {
            Assert.NotEmpty(searches);
            Assert.Equal(searches.Count, matchCounts.Count);

            for (var index = 0; index < searches.Count; index++)
            {
                var search = searches[index];
                Assert.True(search.Expected == matchCounts[index],
                    $"Search row {index + 1} (Search By='{search.SearchBy}', Search Value='{search.Value}', Include Open Schools Only={search.OpenOnly}): " +
                    $"expected {search.Expected} matches but found {matchCounts[index]}.");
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
