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
        private readonly Settings settings;
        private readonly List<(User User, GiasFrontEndViaTheBrowser FrontEnd)> sessions = new();

        public LocalAuthoritiesStepDefinitions(IUsers users, Settings settings)
        {
            this.users = users;
            this.settings = settings;
        }

        [Given("I am logged in as a GIAS as BO and IEBT user")]
        public async Task GivenIAmLoggedInAsAGIASAsBOAndIEBTUser()
        {
            await SignIn(await users.GetBackOfficeUser());
            await SignIn(await users.GetIndependentSchoolsUser());
        }

        private async Task SignIn(User user)
        {
            var frontEnd = new GiasFrontEndViaTheBrowser(settings);
            sessions.Add((user, frontEnd));
            await frontEnd.SignIn(user);
        }

        [When("I open the homepage in the browser")]
        public Task WhenIOpenTheHomepageInTheBrowser()
        {
            return ForEachPage(async page =>
            {
                var response = await page.GotoAsync(WebRoutes.Home);
                Assert.NotNull(response);
                Assert.True(response.Ok, $"Opening the homepage returned HTTP {response.Status}.");
            });
        }

        [Then("the {string} link is available")]
        public Task ThenTheLinkIsAvailable(string name)
        {
            return ForEachPage(async page =>
            {
                var link = page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

                await Expect(link).ToBeEnabledAsync();
                var href = await link.GetAttributeAsync("href");
                Assert.False(string.IsNullOrWhiteSpace(href), $"The '{name}' link has no destination.");
            });
        }

        [When("I follow the {string} link")]
        public Task WhenIFollowTheLink(string name)
        {
            return ForEachPage(page => page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync());
        }

        [Then("the page heading is {string}")]
        public Task ThenThePageHeadingIs(string heading)
        {
            return ForEachPage(page => Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(heading));
        }

        [When("I scroll to the {string} heading")]
        public Task WhenIScrollToTheHeading(string heading)
        {
            return ForEachPage(async page =>
            {
                var locator = page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true });
                await Expect(locator).ToBeVisibleAsync();
                await locator.ScrollIntoViewIfNeededAsync();
                await Expect(locator).ToBeInViewportAsync();
            });
        }

        [Then("the {string} button is available")]
        public Task ThenTheButtonIsAvailable(string name)
        {
            return ForEachPage(async page =>
            {
                var button = page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
                await Expect(button).ToBeVisibleAsync();
                await Expect(button).ToBeEnabledAsync();
            });
        }

        private async Task ForEachPage(Func<IPage, Task> action)
        {
            if (sessions.Count != 2)
            {
                throw new InvalidOperationException("The scenario requires signed-in BO and IEBT browser sessions.");
            }

            foreach (var session in sessions)
            {
                await action(session.FrontEnd.Page);
            }
        }

        [AfterScenario]
        public Task CloseSessions()
        {
            return Task.WhenAll(sessions.Select(async session =>
            {
                try
                {
                    await session.FrontEnd.DisposeAsync();
                }
                finally
                {
                    await users.RemoveUser(session.User);
                }
            }));
        }
    }
}
