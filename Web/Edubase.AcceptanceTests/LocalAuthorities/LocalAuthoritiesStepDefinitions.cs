using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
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

        public LocalAuthoritiesStepDefinitions(IUsers users, Settings settings)
        {
            this.users = users;
            frontEnd = new GiasFrontEndViaTheBrowser(settings);
        }

        private IPage Page => frontEnd.Page;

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
            var response = await Page.GotoAsync(WebRoutes.Home);
            Assert.NotNull(response);
            Assert.True(response.Ok, $"Opening the homepage returned HTTP {response.Status}.");
        }

        [Then("the {string} link is available")]
        public async Task ThenTheLinkIsAvailable(string name)
        {
            var link = Page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

            await Expect(link).ToBeEnabledAsync();
            var href = await link.GetAttributeAsync("href");
            Assert.False(string.IsNullOrWhiteSpace(href), $"The '{name}' link has no destination.");
        }

        [When("I follow the {string} link")]
        public Task WhenIFollowTheLink(string name)
        {
            return Page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
        }

        [Then("the page heading is {string}")]
        public Task ThenThePageHeadingIs(string heading)
        {
            return Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(heading);
        }

        [When("I scroll to the {string} heading")]
        public async Task WhenIScrollToTheHeading(string heading)
        {
            var locator = Page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true });
            await Expect(locator).ToBeVisibleAsync();
            await locator.ScrollIntoViewIfNeededAsync();
            await Expect(locator).ToBeInViewportAsync();
        }

        [Then("the {string} button is available")]
        public async Task ThenTheButtonIsAvailable(string name)
        {
            var button = Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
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
