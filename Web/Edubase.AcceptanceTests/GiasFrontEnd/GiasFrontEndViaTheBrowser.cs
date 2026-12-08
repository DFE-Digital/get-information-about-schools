using System.Globalization;
using System.Web;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Establishments;
using Edubase.AcceptanceTests.Tokens;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.GiasFrontEnd
{
    internal sealed class GiasFrontEndViaTheBrowser : IGiasFrontEnd
    {
        private readonly Settings settings;
        private IPlaywright? playwright;
        private IBrowser? browser;
        private IPage? page;

        public GiasFrontEndViaTheBrowser(Settings settings)
        {
            this.settings = settings;
        }

        private IPage Page => page ?? throw new InvalidOperationException("The browser has not been started.");
        private ILocator SavedFilterOption => Page.GetByLabel("My saved filter set", new() { Exact = true });
        private ILocator TokenField => Page.Locator("#SavedFilterToken");
        private ILocator ResultCount => Page.Locator("#results-container #list-count").First;

        private async Task StartBrowser()
        {
            if (page != null)
            {
                return;
            }

            playwright = await Playwright.CreateAsync();

            browser = await playwright.Chromium.LaunchAsync();

            var baseAddress = new Uri(settings.GiasFrontEnd.BaseAddress);

            var options = new BrowserNewContextOptions
            {
                BaseURL = settings.GiasFrontEnd.BaseAddress,
                ViewportSize = new ViewportSize { Width = 1440, Height = 1000 },
                IgnoreHTTPSErrors = settings.UseLocalSignIn && baseAddress.IsLoopback,
                HttpCredentials = new HttpCredentials
                {
                    Username = settings.GiasFrontEnd.HttpAuthModuleUserName,
                    Password = settings.GiasFrontEnd.HttpAuthModulePassword,
                    Origin = baseAddress.GetLeftPart(UriPartial.Authority)
                }
            };

            var context = await browser.NewContextAsync(options);

            context.SetDefaultTimeout(30_000);

            page = await context.NewPageAsync();
        }

        public async Task SignIn(User user)
        {
            await StartBrowser();

            if (settings.UseLocalSignIn)
            {
                await Page.Context.UnrouteAsync(new System.Text.RegularExpressions.Regex(@"/Account/Login(\?|$)"));

                await new LocalSignInRoute(settings, user).InstallAsync(Page);
            }

            if (Page.Url == "about:blank")
            {
                await Page.GotoAsync("/");
            }

            await Page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).ClickAsync();

            if (settings.UseLocalSignIn)
            {
                await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
            }
            else
            {
                await Page.GetByRole(AriaRole.Link, new() { Name = "Show details", Exact = true }).ClickAsync();
                await Page.Locator("#AssertionModel_NameId").FillAsync(user.NameId);
                await Page.Locator("#AssertionModel_AssertionConsumerServiceUrl")
                    .FillAsync(new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs").AbsoluteUri);
                await Page.Locator("#AssertionModel_Audience").FillAsync("http://edubase.gov");
                await Page.Locator("#binding_post").CheckAsync();

                while (await Page.Locator(".attribute-row").CountAsync() > 0)
                {
                    await Page.Locator(".attribute-row .remove-attribute").First.ClickAsync();
                }

                foreach (var type in new[] { "http://www.edubase.gov.uk/SAUserId", "urn:oid:2.5.4.45" })
                {
                    await Page.GetByRole(AriaRole.Button, new() { Name = "Add attribute", Exact = true }).ClickAsync();
                    var row = Page.Locator(".attribute-row").Last;
                    await row.Locator("input.attribute-type").FillAsync(type);
                    await row.Locator("input.attribute-value").FillAsync(user.AttributeStatementValue);
                }

                await Page.Locator("#login").ClickAsync();
            }

            await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true }))
                .ToBeVisibleAsync(new() { Timeout = 60_000 });
        }

        public async Task SignOut(User user)
        {
            await Page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true }).ClickAsync();
        }

        public async Task<string> TokenizeEstablishmentSearchFilter(EstablishmentSearchFilter filter)
        {
            await StartBrowser();

            using var content = filter.AsFormUrlEncodedContent();

            var query = HttpUtility.ParseQueryString(await content.ReadAsStringAsync());

            query.Remove("c");

            await Page.GotoAsync(WebRoutes.SearchEstablishment);
            await Page.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await Page.Locator("#all-search-submit").ClickAsync();

            if (query.ToString() != "SearchType=EstablishmentAll&z=a")
            {
                await Page.GotoAsync($"/Establishments/Search?{query}");
            }

            await WaitForSearchResults();

            if (filter.EducationPhaseIds.Count > 0)
            {
                await Page.Locator("#option-select-phase-of-education .js-container-head").ClickAsync();

                foreach (var phaseId in filter.EducationPhaseIds.Distinct())
                {
                    var checkbox = Page.Locator($"#option-select-phase-of-education input[value='{phaseId}']");
                    var response = await Page.RunAndWaitForResponseAsync(
                        () => checkbox.CheckAsync(),
                        response => response.Url.Contains("/Search/results-js", StringComparison.OrdinalIgnoreCase));

                    if (!response.Ok)
                    {
                        throw new HttpRequestException($"Filtering search results returned HTTP {response.Status}.");
                    }

                    await Expect(Page.Locator("#results-notification")).ToContainTextAsync("Search results loaded.");
                    await WaitForSearchResults();
                }
            }
            else
            {
                var csrfToken = await Page.Locator("meta[name='csrf-token']").GetAttributeAsync("content")
                    ?? throw new InvalidOperationException("The search page contains no CSRF token.");

                var response = await Page.Context.APIRequest.PostAsync("/api/tokenize", new()
                {
                    Data = await content.ReadAsStringAsync(),
                    Headers = new Dictionary<string, string>
                    {
                        ["Content-Type"] = "application/x-www-form-urlencoded",
                        ["RequestVerificationToken"] = csrfToken
                    }
                });
                try
                {
                    if (!response.Ok)
                    {
                        throw new HttpRequestException($"Tokenizing the filter set returned HTTP {response.Status}.");
                    }

                    var token = (string?) JObject.Parse(await response.TextAsync())["token"]
                        ?? throw new InvalidOperationException("Token not found.");

                    await Page.GotoAsync($"/Establishments/Search?tok={Uri.EscapeDataString(token)}");

                    return token;
                }
                finally
                {
                    await response.DisposeAsync();
                }
            }

            return HttpUtility.ParseQueryString(new Uri(Page.Url).Query)["tok"]
                ?? throw new InvalidOperationException("The search page contains no filter token.");
        }

        public async Task SaveEstablishmentSearchFilter(string token)
        {
            var currentToken = HttpUtility.ParseQueryString(new Uri(Page.Url).Query)["tok"];

            if (currentToken != token)
            {
                await Page.GotoAsync($"/Establishments/Search?tok={Uri.EscapeDataString(token)}");
            }

            await Page.GetByLabel("Custom set (choose filters below)", new() { Exact = true }).CheckAsync();

            var response = await Page.RunAndWaitForResponseAsync(
                () => Page.GetByRole(AriaRole.Button, new() { Name = "Save filter set", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/save-search-token", StringComparison.OrdinalIgnoreCase));

            if (!response.Ok)
            {
                throw new HttpRequestException($"Saving the filter set returned HTTP {response.Status}.");
            }

            await Expect(Page.Locator(".gias-filter-save--alert:not(.hidden)")).ToHaveTextAsync("Filter set saved");
            await Expect(TokenField).ToHaveValueAsync(token);
        }

        public async Task DeleteEstablishmentSearchFilter(string token)
        {
            await StartBrowser();
            await Page.GotoAsync($"/Establishments/Search?tok={Uri.EscapeDataString(token)}");
            var response = await Page.RunAndWaitForResponseAsync(
                () => Page.GetByRole(AriaRole.Button, new() { Name = "Delete my saved filter set", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/save-search-token", StringComparison.OrdinalIgnoreCase));
            if (!response.Ok)
            {
                throw new HttpRequestException($"Deleting the filter set returned HTTP {response.Status}.");
            }

            await Expect(Page.Locator(".gias-filter-save--alert:not(.hidden)")).ToHaveTextAsync("Filter set deleted");
        }

        private async Task WaitForSearchResults()
        {
            await Expect(Page.Locator("#results-container.pending-results-update")).ToHaveCountAsync(0);
            await Expect(ResultCount).ToBeVisibleAsync();
        }

        public async Task<EstablishmentSearchFilterState> GetEstablishmentSearchFilterState()
        {
            await WaitForSearchResults();
            await Expect(ResultCount).ToBeVisibleAsync();
            var phaseValues = await Page.Locator("#option-select-phase-of-education input[name='c']:checked")
                .EvaluateAllAsync<string[]>("inputs => inputs.map(input => input.value)");

            return new EstablishmentSearchFilterState
            {
                SavedToken = await TokenField.InputValueAsync(),
                IsSavedFilterSelected = await SavedFilterOption.IsCheckedAsync(),
                IsSavedFilterAvailable = await SavedFilterOption.IsEnabledAsync(),
                EducationPhaseIds = phaseValues.Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray(),
                ResultCount = await ResultCount.InnerTextAsync()
            };
        }

        public async Task<EstablishmentSearchResults> GetEstablishmentSearchResults(string token)
        {
            await StartBrowser();
            await Page.GotoAsync($"/Establishments/Search?tok={Uri.EscapeDataString(token)}");
            return await ReadSearchResults(token);
        }

        public async Task<EstablishmentSearchResults> GetEstablishmentSearchResults(EstablishmentSearchFilter filter)
        {
            var token = await TokenizeEstablishmentSearchFilter(filter);
            return await ReadSearchResults(token);
        }

        private async Task<EstablishmentSearchResults> ReadSearchResults(string token)
        {
            var results = await GetAsync<List<EstablishmentSearchResult>>(
                $"/Establishments/Search/results-json?tok={Uri.EscapeDataString(token)}");
            return new EstablishmentSearchResults { Establishments = results };
        }

        public async Task<T> GetAsync<T>(string url)
        {
            await StartBrowser();

            var response = await Page.Context.APIRequest.GetAsync(url);

            try
            {
                if (!response.Ok)
                {
                    throw new HttpRequestException($"GET '{url}' returned HTTP {response.Status}.");
                }

                return JsonConvert.DeserializeObject<T>(await response.TextAsync())
                    ?? throw new InvalidOperationException($"No JSON value returned by '{url}'.");
            }
            finally
            {
                await response.DisposeAsync();
            }
        }

        public async Task<IHtmlDocument> GetHtmlAsync(string url)
        {
            await StartBrowser();

            var response = await Page.GotoAsync(url)
                ?? throw new InvalidOperationException($"No response returned by '{url}'.");

            if (!response.Ok)
            {
                throw new HttpRequestException($"GET '{url}' returned HTTP {response.Status}.");
            }

            return await new HtmlParser().ParseDocumentAsync(await Page.ContentAsync());
        }

        public async Task<IHtmlDocument> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> formData)
        {
            await StartBrowser();

            var form = Page.Context.APIRequest.CreateFormData();

            foreach (var field in formData)
            {
                form.Append(field.Key, field.Value);
            }

            var response = await Page.Context.APIRequest.PostAsync(url, new() { Form = form });

            try
            {
                if (!response.Ok)
                {
                    throw new HttpRequestException($"POST '{url}' returned HTTP {response.Status}.");
                }

                return await new HtmlParser().ParseDocumentAsync(await response.TextAsync());
            }
            finally
            {
                await response.DisposeAsync();
            }
        }

        public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (browser != null)
                {
                    await browser.CloseAsync();
                }
            }
            finally
            {
                playwright?.Dispose();
                browser = null;
                playwright = null;
                page = null;
            }
        }
    }
}
