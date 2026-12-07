using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Tokens;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using Reqnroll;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests
{
    [Binding]
    [Scope(Feature = "Tokens")]
    internal class TokensStepDefinitions
    {
        private readonly IUsers users;
        private readonly Settings settings;

        private IPlaywright? playwright;
        private IBrowser? browser;
        private IPage page = null!;
        private User user = null!;
        private string savedToken = "";
        private string resultCount = "";

        public TokensStepDefinitions(IUsers users, Settings settings)
        {
            this.users = users;
            this.settings = settings;
        }

        private ILocator SavedFilterOption => page.GetByLabel("My saved filter set", new() { Exact = true });
        private ILocator TokenField => page.Locator("#SavedFilterToken");
        private ILocator ResultCount => page.Locator("#results-container #list-count").First;
        private ILocator PrimaryFilter => page.Locator("#option-select-phase-of-education")
            .GetByLabel("Primary (all through included)", new() { Exact = true });

        [BeforeScenario]
        public async Task StartBrowser()
        {
            user = await users.GetBackOfficeUser();

            playwright = await Playwright.CreateAsync();
            browser = await playwright.Chromium.LaunchAsync();

            var baseAddress = new Uri(settings.GiasFrontEnd.BaseAddress);
            var options = new BrowserNewContextOptions
            {
                BaseURL = settings.GiasFrontEnd.BaseAddress,
                ViewportSize = new ViewportSize { Width = 1440, Height = 1000 },
                IgnoreHTTPSErrors = settings.UseLocalSignIn && baseAddress.IsLoopback
            };

            // The setting has the form "username:password"; the password may itself contain colons.
            var credentials = settings.GiasFrontEnd.HttpAuthModuleCredentials;
            if (!string.IsNullOrEmpty(credentials))
            {
                var separator = credentials.IndexOf(':');
                options.HttpCredentials = new HttpCredentials
                {
                    Username = credentials[..separator],
                    Password = credentials[(separator + 1)..],
                    Origin = baseAddress.GetLeftPart(UriPartial.Authority)
                };
            }

            var context = await browser.NewContextAsync(options);
            context.SetDefaultTimeout(30_000);
            page = await context.NewPageAsync();

            if (settings.UseLocalSignIn)
                await new LocalSignInRoute(settings, user).InstallAsync(page);
        }

        [AfterScenario]
        public async Task CloseBrowser()
        {
            if (browser != null)
                await browser.CloseAsync();

            playwright?.Dispose();
        }

        [Given("that I am a logged-in GIAS user")]
        public async Task GivenThatIAmALogged_InGIASUser()
        {
            await page.GotoAsync("/");
            await SignInAsync();
        }

        [Given("I have applied one or more filters within GIAS")]
        public async Task GivenIHaveAppliedOneOrMoreFiltersWithinGIAS()
        {
            await page.GotoAsync("/Search?SelectedTab=Establishments");
            await page.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await page.Locator("#all-search-submit").ClickAsync();

            // Expand the collapsible group, then wait for the AJAX results refresh the tick triggers.
            await page.Locator("#option-select-phase-of-education .js-container-head").ClickAsync();
            await page.RunAndWaitForResponseAsync(
                () => PrimaryFilter.CheckAsync(),
                response => response.Url.Contains("/Search/results-js", StringComparison.OrdinalIgnoreCase));
            await Expect(page.Locator("#results-notification")).ToContainTextAsync("Search results loaded.");

            resultCount = await ResultCount.InnerTextAsync();
        }

        [When("I save the selected filters as a filter set")]
        public async Task WhenISaveTheSelectedFiltersAsAFilterSet()
        {
            await page.GetByLabel("Custom set (choose filters below)", new() { Exact = true }).CheckAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Save filter set", Exact = true }).ClickAsync();
            await Expect(page.Locator(".gias-filter-save--alert:not(.hidden)")).ToHaveTextAsync("Filter set saved");

            savedToken = await TokenField.InputValueAsync();
        }

        [When("I log out of GIAS")]
        public async Task WhenILogOutOfGIAS()
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true }).ClickAsync();
        }

        [When("I subsequently log back into GIAS using the same user account")]
        public async Task WhenISubsequentlyLogBackIntoGIASUsingTheSameUserAccount()
        {
            await SignInAsync();
        }

        [Then("the system should remember my previously saved filter set")]
        public async Task ThenTheSystemShouldRememberMyPreviouslySavedFilterSet()
        {
            await Expect(TokenField).ToHaveValueAsync(savedToken);
            await Expect(SavedFilterOption).ToBeCheckedAsync();
        }

        [Then("my saved filter set should be available for me to select and apply")]
        public async Task ThenMySavedFilterSetShouldBeAvailableForMeToSelectAndApply()
        {
            await Expect(SavedFilterOption).ToBeEnabledAsync();
        }

        [Then("the saved filter set should retain the filter criteria I previously selected")]
        public async Task ThenTheSavedFilterSetShouldRetainTheFilterCriteriaIPreviouslySelected()
        {
            await Expect(PrimaryFilter).ToBeCheckedAsync();
        }

        [Then("applying the saved filter set should return the same filtering results.")]
        public async Task ThenApplyingTheSavedFilterSetShouldReturnTheSameFilteringResults_()
        {
            await Expect(ResultCount).ToHaveTextAsync(resultCount);
        }

        private async Task SignInAsync()
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).ClickAsync();

            if (settings.UseLocalSignIn)
            {
                // LocalSignInRoute serves a page with a single "Sign in" button that posts the SAML response.
                await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
            }
            else
            {
                await page.GetByRole(AriaRole.Link, new() { Name = "Show details", Exact = true }).ClickAsync();
                await page.Locator("#AssertionModel_NameId").FillAsync(user.NameId);
                await page.Locator("#AssertionModel_AssertionConsumerServiceUrl")
                    .FillAsync(new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs").AbsoluteUri);
                await page.Locator("#AssertionModel_Audience").FillAsync("http://edubase.gov");
                await page.Locator("#binding_post").CheckAsync();

                while (await page.Locator(".attribute-row").CountAsync() > 0)
                    await page.Locator(".attribute-row .remove-attribute").First.ClickAsync();

                foreach (var type in new[] { "http://www.edubase.gov.uk/SAUserId", "urn:oid:2.5.4.45" })
                {
                    await page.GetByRole(AriaRole.Button, new() { Name = "Add attribute", Exact = true }).ClickAsync();
                    var row = page.Locator(".attribute-row").Last;
                    await row.Locator("input.attribute-type").FillAsync(type);
                    await row.Locator("input.attribute-value").FillAsync(user.AttributeStatementValue);
                }

                await page.Locator("#login").ClickAsync();
            }

            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true }))
                .ToBeVisibleAsync(new() { Timeout = 60_000 });
        }
    }
}
