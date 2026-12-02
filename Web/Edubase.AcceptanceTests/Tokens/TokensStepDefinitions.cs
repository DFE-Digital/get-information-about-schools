using System.Globalization;
using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Tokens;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using Reqnroll;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests
{
    [Binding]
    [Scope(Feature = "Tokens")]
    public class TokensStepDefinitions
    {
        private readonly ScenarioContext scenarioContext;
        private IPlaywright? playwright;
        private IBrowser? browser;
        private IBrowserContext? context;
        private IPage? page;
        private TokensBrowserSignIn? signIn;
        private string? originalSavedToken;
        private string savedSearchToken = "";
        private string[] selectedFilters = Array.Empty<string>();
        private SearchSnapshot? originalResults;
        private bool savedFilterChanged;

        private IPage Page => page ?? throw new InvalidOperationException("The Tokens browser has not been started.");

        public TokensStepDefinitions(ScenarioContext scenarioContext)
        {
            this.scenarioContext = scenarioContext;
        }

        [BeforeScenario]
        public async Task StartBrowser()
        {
            var settings = Settings.CreateFromXml(Path.Join("Configuration", "acceptance.tests.config.alwaysignore"));
            if (settings.Environment.ToLowerInvariant() is not ("dev" or "test" or "sandbox1" or "sandbox2"))
                throw new InvalidOperationException("Tokens browser tests must only run against dev, test or sandbox environments.");

            var user = await new UsersFromHardCodedValues(settings.Environment).GetBackOfficeUser();
            var nameId = Environment.GetEnvironmentVariable("GIAS_TOKENS_NAME_ID");
            var userId = Environment.GetEnvironmentVariable("GIAS_TOKENS_USER_ID");
            if (nameId != null || userId != null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(nameId);
                ArgumentException.ThrowIfNullOrWhiteSpace(userId);
                user = new User { NameId = nameId, AttributeStatementValue = userId };
            }

            playwright = await Playwright.CreateAsync();
            browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = !string.Equals(Environment.GetEnvironmentVariable("GIAS_TOKENS_HEADED"), "true", StringComparison.OrdinalIgnoreCase)
            });

            var options = new BrowserNewContextOptions
            {
                BaseURL = settings.GiasFrontEnd.BaseAddress,
                ViewportSize = new ViewportSize { Width = 1440, Height = 1000 },
                IgnoreHTTPSErrors = settings.UseLocalSignIn && new Uri(settings.GiasFrontEnd.BaseAddress).IsLoopback
            };
            var credentials = settings.GiasFrontEnd.HttpAuthModuleCredentials;
            if (!string.IsNullOrEmpty(credentials))
            {
                var separator = credentials.IndexOf(':');
                if (separator < 1)
                    throw new InvalidOperationException("HttpAuthModule.Credentials must contain username:password.");
                options.HttpCredentials = new HttpCredentials
                {
                    Username = credentials[..separator],
                    Password = credentials[(separator + 1)..],
                    Origin = new Uri(settings.GiasFrontEnd.BaseAddress).GetLeftPart(UriPartial.Authority)
                };
            }

            context = await browser.NewContextAsync(options);
            context.SetDefaultTimeout(30_000);
            context.SetDefaultNavigationTimeout(60_000);
            await context.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true, Sources = true });
            page = await context.NewPageAsync();
            signIn = new TokensBrowserSignIn(settings, user);
            await signIn.ConfigureAsync(Page);
        }

        [Given("that I am a logged-in GIAS user")]
        public async Task GivenThatIAmALogged_InGIASUser()
        {
            await Page.GotoAsync("/");
            var rejectCookies = Page.GetByRole(AriaRole.Button, new() { Name = "Reject analytics cookies", Exact = true });
            if (await rejectCookies.IsVisibleAsync())
            {
                await rejectCookies.ClickAsync();
                await Page.GetByRole(AriaRole.Button, new() { Name = "Hide this message", Exact = true }).ClickAsync();
            }
            await SignInAsync();
        }

        [Given("I have applied one or more filters within GIAS")]
        public async Task GivenIHaveAppliedOneOrMoreFiltersWithinGIAS()
        {
            await OpenAllEstablishmentsAsync();
            originalSavedToken = await Page.Locator("#SavedFilterToken").InputValueAsync();
            await UpdateResultsAsync(() => Page.GetByLabel("Open establishments", new() { Exact = true }).CheckAsync());
            await CheckFilterAsync("#option-select-phase-of-education", "Primary (all through included)");
            await CheckFilterAsync("#option-select-local-authority", "City of London");
            selectedFilters = await ReadSelectedFiltersAsync();
            Assert.NotEmpty(selectedFilters);
            originalResults = await ReadAllResultsAsync();
        }

        [When("I save the selected filters as a filter set")]
        public async Task WhenISaveTheSelectedFiltersAsAFilterSet()
        {
            await Page.GetByLabel("Custom set (choose filters below)", new() { Exact = true }).CheckAsync();
            savedFilterChanged = true;
            await SaveFilterAsync();
            savedSearchToken = await Page.Locator("#SavedFilterToken").InputValueAsync();
            Assert.False(string.IsNullOrWhiteSpace(savedSearchToken), "Saving through the UI must produce a filter token.");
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
            await SignInAsync();
        }

        [Then("the system should remember my previously saved filter set")]
        public async Task ThenTheSystemShouldRememberMyPreviouslySavedFilterSet()
        {
            await Expect(Page.Locator("#search-results-establishments")).ToBeVisibleAsync();
            await Expect(Page.Locator("#SavedFilterToken")).ToHaveValueAsync(savedSearchToken);
            await Expect(Page.GetByLabel("My saved filter set", new() { Exact = true })).ToBeCheckedAsync();
        }

        [Then("my saved filter set should be available for me to select and apply")]
        public async Task ThenMySavedFilterSetShouldBeAvailableForMeToSelectAndApply()
        {
            await UpdateResultsAsync(() => Page.GetByLabel("All establishments", new() { Exact = true }).CheckAsync());
            Assert.Empty(await ReadSelectedFiltersAsync());
            var savedFilter = Page.GetByLabel("My saved filter set", new() { Exact = true });
            await Expect(savedFilter).ToBeVisibleAsync();
            await Expect(savedFilter).ToBeEnabledAsync();
            await savedFilter.CheckAsync();
            await Expect(Page.Locator("#SavedFilterToken")).ToHaveValueAsync(savedSearchToken);
            await Expect(savedFilter).ToBeCheckedAsync();
            await Expect(Page.Locator("#results-container .result-urn-value").First).ToBeVisibleAsync();
        }

        [Then("the saved filter set should retain the filter criteria I previously selected")]
        public async Task ThenTheSavedFilterSetShouldRetainTheFilterCriteriaIPreviouslySelected()
        {
            Assert.Equal(selectedFilters, await ReadSelectedFiltersAsync());
            await Expect(Page.Locator("#sortby-selector")).ToHaveValueAsync("a");
        }

        [Then("applying the saved filter set should return the same filtering results.")]
        public async Task ThenApplyingTheSavedFilterSetShouldReturnTheSameFilteringResults_()
        {
            Assert.NotNull(originalResults);
            var reappliedResults = await ReadAllResultsAsync();
            Assert.Equal(originalResults.Total, reappliedResults.Total);
            Assert.Equal(originalResults.Urns, reappliedResults.Urns);
        }

        private async Task SignInAsync()
        {
            if (signIn == null)
                throw new InvalidOperationException("The Tokens sign-in helper has not been configured.");
            await signIn.SignInAsync(Page);
        }

        private async Task OpenAllEstablishmentsAsync()
        {
            await Page.GotoAsync("/Search?SelectedTab=Establishments");
            await Page.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await Page.Locator("#include-open-establishments-all").UncheckAsync();
            await Page.Locator("#all-search-submit").ClickAsync();
            await Expect(Page.Locator("#search-results-establishments")).ToBeVisibleAsync();
            await Expect(Page.Locator("#sortby-selector")).ToHaveValueAsync("a");
        }

        private async Task CheckFilterAsync(string containerSelector, string label)
        {
            var container = Page.Locator(containerSelector);
            var checkbox = container.GetByLabel(label, new() { Exact = true });
            if (!await checkbox.IsVisibleAsync())
                await container.Locator(".js-container-head").ClickAsync();
            await UpdateResultsAsync(() => checkbox.CheckAsync());
            await Expect(checkbox).ToBeCheckedAsync();
        }

        private async Task UpdateResultsAsync(Func<Task> action)
        {
            var response = await Page.RunAndWaitForResponseAsync(action, response =>
                new Uri(response.Url).AbsolutePath.EndsWith("/Search/results-js", StringComparison.OrdinalIgnoreCase));
            Assert.True(response.Ok, $"Updating search results returned HTTP {response.Status}.");
            await Expect(Page.Locator("#results-notification")).ToContainTextAsync("Search results loaded.");
            await Expect(Page.Locator("#results-container.pending-results-update")).ToHaveCountAsync(0);
            await Expect(Page.Locator("#sortby-selector")).ToBeEnabledAsync();
        }

        private async Task SaveFilterAsync()
        {
            await SavePreferenceAsync(() => Page.GetByRole(AriaRole.Button, new() { Name = "Save filter set", Exact = true }).ClickAsync());
            await Expect(Page.Locator("#gias-filterset--save-container .gias-filter-save--alert")).ToHaveTextAsync("Filter set saved");
            await Expect(Page.GetByLabel("My saved filter set", new() { Exact = true })).ToBeEnabledAsync();
        }

        private async Task SavePreferenceAsync(Func<Task> action)
        {
            var response = await Page.RunAndWaitForResponseAsync(action, response =>
                new Uri(response.Url).AbsolutePath == "/api/save-search-token" && response.Request.Method == "POST");
            Assert.True(response.Ok, $"Saving the filter preference returned HTTP {response.Status}.");
            await response.FinishedAsync();
        }

        private Task<string[]> ReadSelectedFiltersAsync() => Page
            .Locator("#filter-form input[type='checkbox'][name]:checked")
            .EvaluateAllAsync<string[]>("elements => [...new Set(elements.map(element => `${element.name}=${element.value}`))].sort()");

        private async Task<SearchSnapshot> ReadAllResultsAsync()
        {
            await Expect(Page.Locator("#results-container .result-urn-value").First).ToBeVisibleAsync();
            var firstPageUrl = Page.Url;
            var total = int.Parse(await Page.Locator("#results-container #list-count").First.InnerTextAsync(), CultureInfo.InvariantCulture);
            Assert.True(total > 0, "The chosen filters must return establishments to make this scenario meaningful.");
            var urns = new List<string>();
            while (true)
            {
                urns.AddRange((await Page.Locator("#results-container .result-urn-value").AllTextContentsAsync()).Select(urn => urn.Trim()));
                Assert.True(urns.Count <= total, "Pagination returned more establishments than the advertised result count.");
                var next = Page.GetByRole(AriaRole.Link, new() { Name = "Next page", Exact = true }).First;
                if (await next.CountAsync() == 0)
                    break;
                var previousUrl = Page.Url;
                await next.ClickAsync();
                await Page.WaitForLoadStateAsync(LoadState.Load);
                Assert.NotEqual(previousUrl, Page.Url);
                await Expect(Page.Locator("#results-container .result-urn-value").First).ToBeVisibleAsync();
            }
            Assert.Equal(total, urns.Count);
            Assert.Equal(total, urns.Distinct().Count());
            if (Page.Url != firstPageUrl)
                await Page.GotoAsync(firstPageUrl);
            return new SearchSnapshot(total, urns.ToArray());
        }

        [AfterScenario]
        public async Task CloseBrowser()
        {
            try
            {
                if (context != null)
                {
                    if (scenarioContext.TestError != null && page != null)
                    {
                        var artifacts = Path.Join(AppContext.BaseDirectory, "Tokens", "artifacts", Guid.NewGuid().ToString("N"));
                        Directory.CreateDirectory(artifacts);
                        await Page.ScreenshotAsync(new() { Path = Path.Join(artifacts, "failure.png"), FullPage = true });
                        await context.Tracing.StopAsync(new() { Path = Path.Join(artifacts, "trace.zip") });
                        Console.WriteLine($"Tokens browser failure artifacts: {artifacts}");
                    }
                    else
                    {
                        await context.Tracing.StopAsync();
                    }

                    if (savedFilterChanged)
                    {
                        await Page.GotoAsync("/");
                        if (await Page.Locator("#login-link").IsVisibleAsync())
                            await SignInAsync();
                        var csrfToken = await Page.Locator("meta[name='csrf-token']").GetAttributeAsync("content");
                        Assert.False(string.IsNullOrWhiteSpace(csrfToken), "Restoring the test account requires the page's anti-forgery token.");

                        // Teardown must also restore legacy empty sets that the UI no longer allows saving.
                        var response = await context.APIRequest.PostAsync("/api/save-search-token", new()
                        {
                            DataObject = new { token = string.IsNullOrEmpty(originalSavedToken) ? null : originalSavedToken },
                            Headers = new Dictionary<string, string> { ["RequestVerificationToken"] = csrfToken! }
                        });
                        try
                        {
                            Assert.Equal(204, response.Status);
                        }
                        finally
                        {
                            await response.DisposeAsync();
                        }
                        await Page.GotoAsync("/Establishments/Search?SearchType=EstablishmentAll");
                        await Expect(Page.Locator("#SavedFilterToken")).ToHaveValueAsync(originalSavedToken ?? "");
                    }
                }
            }
            finally
            {
                try
                {
                    if (context != null)
                        await context.CloseAsync();
                }
                finally
                {
                    try
                    {
                        if (browser != null)
                            await browser.CloseAsync();
                    }
                    finally
                    {
                        playwright?.Dispose();
                    }
                }
            }
        }

        private sealed record SearchSnapshot(int Total, string[] Urns);
    }
}
