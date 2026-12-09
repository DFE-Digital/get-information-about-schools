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

        public EstablishmentsStepDefinitions(IUsers users, IGiasFrontEnd frontEnd)
        {
            this.users = users;
            this.frontEnd = frontEnd;
        }

        private GiasEstablishmentDetailsPage EstablishmentDetailsPage => currentGiasPage as GiasEstablishmentDetailsPage
            ?? throw new InvalidOperationException(
                $"Expected the establishment details page but the current page is {currentGiasPage?.GetType().Name ?? "not open"}.");

        [Given("a user is not signed in")]
        public void GivenAUserIsNotSignedIn()
        {
            // Each scenario receives a new, unauthenticated browser session.
        }

        [Given("a back office user is signed in")]
        public async Task GivenTheUserIsABackOfficeUser()
        {
            user = await users.GetBackOfficeUser();

            await frontEnd.SignIn(user);
        }

        [Given("an IEBT user is signed in")]
        public async Task GivenTheUserIsAnIEBTUser()
        {
            user = await users.GetIEBTUser();

            await frontEnd.SignIn(user);
        }

        [Given("an Academies Operations and Strategy user is signed in")]
        public async Task GivenTheUserIsAnAcademiesOperationsAndStrategyUser()
        {
            user = await users.GetAcademiesOperationsAndStrategyUser();

            await frontEnd.SignIn(user);
        }

        [When("the user searches for the Establishment named {string}")]
        public async Task WhenTheUserSearchesForTheEstablishmentNamed(string name)
        {
            await SearchForEstablishmentNamed(name, openOnly: false);
        }

        [When("the user searches for the open Establishment named {string}")]
        public async Task WhenTheUserSearchesForTheOpenEstablishmentNamed(string name)
        {
            await SearchForEstablishmentNamed(name, openOnly: true);
        }

        [When("the user immediately searches for the open Establishment named {string}")]
        public async Task WhenTheUserImmediatelySearchesForTheOpenEstablishmentNamed(string name)
        {
            await SearchForEstablishmentNamed(name, openOnly: true, waitForSuggestions: false);
        }

        private async Task SearchForEstablishmentNamed(string name, bool openOnly, bool waitForSuggestions = true)
        {
            var searchPage = await frontEnd.OpenEstablishmentSearchPage();

            currentGiasPage = await searchPage.SearchByName(name, openOnly, waitForSuggestions);

            if (currentGiasPage is GiasEstablishmentSearchResultsPage resultsPage
                && !await resultsPage.NoResultsMessage.IsVisibleAsync())
            {
                currentGiasPage = await resultsPage.OpenEstablishment(name);
            }
        }

        [Then("the Establishment Name is {string}")]
        public async Task ThenTheEstablishmentNameIs(string name)
        {
            await Expect(EstablishmentDetailsPage.Name).ToHaveTextAsync(name);
        }

        [Then("the Establishment Type is {string}")]
        public async Task ThenTheEstablishmentTypeIs(string type)
        {
            await Expect(EstablishmentDetailsPage.EstablishmentType).ToHaveTextAsync(type);
        }

        [Then("the Establishment is not found")]
        public async Task ThenTheEstablishmentIsNotFound()
        {
            switch (currentGiasPage)
            {
                case GiasEstablishmentSearchPage searchPage:
                    await Expect(searchPage.NoMatchError).ToBeVisibleAsync();
                    break;
                case GiasEstablishmentSearchResultsPage resultsPage:
                    await Expect(resultsPage.NoResultsMessage).ToBeVisibleAsync();
                    break;
                default:
                    Assert.Fail($"Expected a search with no matches but the current page is {currentGiasPage?.GetType().Name ?? "not open"}.");
                    break;
            }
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
