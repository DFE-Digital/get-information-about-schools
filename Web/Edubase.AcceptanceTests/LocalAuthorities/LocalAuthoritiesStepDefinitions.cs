using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.LocalAuthorities
{
    [Binding]
    [Scope(Feature = "LocalAuthorities")]
    internal sealed class LocalAuthoritiesStepDefinitions
    {
        private readonly IUsers users;
        private readonly GiasFrontEndViaTheBrowser frontEnd;
        private User? user;
        private GiasPage? currentGiasPage;

        public LocalAuthoritiesStepDefinitions(IUsers users, Settings settings)
        {
            this.users = users;
            frontEnd = new GiasFrontEndViaTheBrowser(settings);
        }

        private GiasPage CurrentGiasPage => currentGiasPage
            ?? throw new InvalidOperationException("Open the GIAS home page before interacting with its content.");

        [Given("I am logged in to GIAS as a {string} user")]
        public async Task GivenIAmLoggedInToGiasAsAUser(string role)
        {
            user = role switch
            {
                "BO" => await users.GetBackOfficeUser(),
                "IEBT" => await users.GetIndependentSchoolsUser(),
                _ => throw new ArgumentException($"Unknown GIAS user role '{role}'.", nameof(role))
            };

            await frontEnd.SignIn(user);
        }

        [When("I open the homepage in the browser")]
        public async Task WhenIOpenTheHomepageInTheBrowser()
        {
            currentGiasPage = await frontEnd.OpenHomePage();
        }

        [Then("the {string} link is available")]
        public async Task ThenTheLinkIsAvailable(string name)
        {
            var link = CurrentGiasPage.Link(name);

            await Expect(link).ToBeEnabledAsync();
            var href = await link.GetAttributeAsync("href");
            Assert.False(string.IsNullOrWhiteSpace(href), $"The '{name}' link has no destination.");
        }

        [When("I follow the {string} link")]
        public async Task WhenIFollowTheLink(string name)
        {
            currentGiasPage = CurrentGiasPage switch
            {
                GiasHomePage homePage when name == "Tools" => await homePage.OpenToolsPage(),
                GiasToolsPage toolsPage when name == "View independent schools' next significant action dates"
                    => await toolsPage.OpenIndependentSchoolsActionDatesPage(),
                _ => throw new InvalidOperationException($"No navigation is defined for '{name}' from {CurrentGiasPage.GetType().Name}.")
            };
        }

        [Then("the page heading is {string}")]
        public Task ThenThePageHeadingIs(string heading)
        {
            return Expect(CurrentGiasPage.PageHeading).ToHaveTextAsync(heading);
        }

        [When("I scroll to the {string} heading")]
        public async Task WhenIScrollToTheHeading(string heading)
        {
            var locator = CurrentGiasPage.Heading(heading);
            await Expect(locator).ToBeVisibleAsync();
            await locator.ScrollIntoViewIfNeededAsync();
            await Expect(locator).ToBeInViewportAsync();
        }

        [Then("the {string} button is available")]
        public async Task ThenTheButtonIsAvailable(string name)
        {
            var button = CurrentGiasPage.Button(name);
            await Expect(button).ToBeVisibleAsync();
            await Expect(button).ToBeEnabledAsync();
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
