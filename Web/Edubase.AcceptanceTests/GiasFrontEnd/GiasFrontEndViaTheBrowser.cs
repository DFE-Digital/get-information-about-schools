using System.Globalization;
using System.Web;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Establishments;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.SigninAuthorities.Pages;
using Edubase.AcceptanceTests.Tokens;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.GiasFrontEnd
{
    internal sealed class GiasFrontEndViaTheBrowser : IGiasFrontEnd, IEstablishments, IDisposable, IAsyncDisposable
    {
        private readonly Settings settings;
        private IPlaywright? playwright;
        private IBrowser? browser;
        private IPage? browserTab;

        public GiasFrontEndViaTheBrowser(Settings settings)
        {
            this.settings = settings;
        }

        private IPage BrowserTab => browserTab ?? throw new InvalidOperationException("The browser has not been started.");
        private GiasNavigation GiasNavigation => new(BrowserTab);
        private GiasHomePage HomePage => new(BrowserTab);
        private GiasEstablishmentSearchPage SearchPage => new(BrowserTab);
        private GiasEstablishmentSearchResultsPage SearchResultsPage => new(BrowserTab);
        private AzureSignInSimulatorPage AzureSimulatorPage => new(BrowserTab);
        private LocalSignInSimulatorPage LocalSimulatorPage => new(BrowserTab);

        private async Task StartBrowser()
        {
            if (browserTab != null)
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

            browserTab = await context.NewPageAsync();
        }

        public async Task<GiasHomePage> OpenHomePage()
        {
            await StartBrowser();
            var homePage = HomePage;
            await homePage.OpenAsync();
            return homePage;
        }

        public async Task SignIn(User user)
        {
            await StartBrowser();

            if (settings.UseLocalSignIn)
            {
                await BrowserTab.Context.UnrouteAsync(new System.Text.RegularExpressions.Regex(@"/Account/Login(\?|$)"));

                await new LocalSignInRoute(settings, user).InstallAsync(BrowserTab);
            }

            if (BrowserTab.Url == "about:blank")
            {
                await OpenHomePage();
            }

            await GiasNavigation.SignInLink.ClickAsync();

            if (settings.UseLocalSignIn)
            {
                await LocalSimulatorPage.SubmitSignInToGias();
            }
            else
            {
                var assertionConsumerServiceUrl = new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs");
                await AzureSimulatorPage.SubmitSignInToGias(user, assertionConsumerServiceUrl);
            }

            await Expect(GiasNavigation.SignOutLink)
                .ToBeVisibleAsync(new() { Timeout = 60_000 });
        }

        public async Task SignOut(User user)
        {
            await GiasNavigation.SignOutLink.ClickAsync();
        }

        public async Task<Establishment?> FindEstablishment(string name)
        {
            await StartBrowser();
            await SearchPage.OpenAsync();
            var destination = await SearchPage.SearchByName(name);

            if (destination is GiasEstablishmentSearchPage)
            {
                return null;
            }

            if (destination is GiasEstablishmentSearchResultsPage resultsPage)
            {
                if (await resultsPage.NoResultsMessage.IsVisibleAsync())
                {
                    return null;
                }

                destination = await resultsPage.OpenEstablishment(name);
            }

            if (destination is not GiasEstablishmentDetailsPage detailsPage)
            {
                throw new InvalidOperationException($"Unexpected establishment search destination '{destination.GetType().Name}'.");
            }

            return await detailsPage.ReadEstablishment();
        }

        public async Task<string> TokenizeEstablishmentSearchFilter(EstablishmentSearchFilter filter)
        {
            await StartBrowser();

            using var content = filter.AsFormUrlEncodedContent();

            var query = HttpUtility.ParseQueryString(await content.ReadAsStringAsync());

            query.Remove("c");

            await SearchPage.OpenAsync();
            var searchResultsPage = await SearchPage.SearchAllEstablishments();

            if (query.ToString() != "SearchType=EstablishmentAll&z=a")
            {
                await searchResultsPage.OpenQueryAsync(query.ToString());
            }

            await WaitForSearchResults();

            if (filter.EducationPhaseIds.Count > 0)
            {
                await searchResultsPage.EducationPhaseHeading.ClickAsync();

                foreach (var phaseId in filter.EducationPhaseIds.Distinct())
                {
                    var checkbox = searchResultsPage.EducationPhase(phaseId);
                    var response = await BrowserTab.RunAndWaitForResponseAsync(
                        () => checkbox.CheckAsync(),
                        response => response.Url.Contains("/Search/results-js", StringComparison.OrdinalIgnoreCase));

                    if (!response.Ok)
                    {
                        throw new HttpRequestException($"Filtering search results returned HTTP {response.Status}.");
                    }

                    await Expect(searchResultsPage.ResultsNotification).ToContainTextAsync("Search results loaded.");
                    await WaitForSearchResults();
                }
            }
            else
            {
                var csrfToken = await searchResultsPage.CsrfToken.GetAttributeAsync("content")
                    ?? throw new InvalidOperationException("The search page contains no CSRF token.");

                var response = await BrowserTab.Context.APIRequest.PostAsync("/api/tokenize", new()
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

                    await searchResultsPage.OpenFilterAsync(token);

                    return token;
                }
                finally
                {
                    await response.DisposeAsync();
                }
            }

            return searchResultsPage.CurrentFilterToken
                ?? throw new InvalidOperationException("The search page contains no filter token.");
        }

        public async Task SaveEstablishmentSearchFilter(string token)
        {
            var currentToken = SearchResultsPage.CurrentFilterToken;

            if (currentToken != token)
            {
                await SearchResultsPage.OpenFilterAsync(token);
            }

            await SearchResultsPage.CustomFilterOption.CheckAsync();

            var response = await BrowserTab.RunAndWaitForResponseAsync(
                () => SearchResultsPage.Button("Save filter set").ClickAsync(),
                response => response.Url.Contains("/api/save-search-token", StringComparison.OrdinalIgnoreCase));

            if (!response.Ok)
            {
                throw new HttpRequestException($"Saving the filter set returned HTTP {response.Status}.");
            }

            await Expect(SearchResultsPage.FilterAlert).ToHaveTextAsync("Filter set saved");
            await Expect(SearchResultsPage.TokenField).ToHaveValueAsync(token);
        }

        public async Task DeleteEstablishmentSearchFilter(string token)
        {
            await StartBrowser();
            await SearchResultsPage.OpenFilterAsync(token);
            var response = await BrowserTab.RunAndWaitForResponseAsync(
                () => SearchResultsPage.Button("Delete my saved filter set").ClickAsync(),
                response => response.Url.Contains("/api/save-search-token", StringComparison.OrdinalIgnoreCase));
            if (!response.Ok)
            {
                throw new HttpRequestException($"Deleting the filter set returned HTTP {response.Status}.");
            }

            await Expect(SearchResultsPage.FilterAlert).ToHaveTextAsync("Filter set deleted");
        }

        private async Task WaitForSearchResults()
        {
            await Expect(SearchResultsPage.PendingResults).ToHaveCountAsync(0);
            await Expect(SearchResultsPage.ResultCount).ToBeVisibleAsync();
        }

        public async Task<EstablishmentSearchFilterState> GetEstablishmentSearchFilterState()
        {
            await WaitForSearchResults();
            await Expect(SearchResultsPage.ResultCount).ToBeVisibleAsync();
            var phaseValues = await SearchResultsPage.SelectedEducationPhases
                .EvaluateAllAsync<string[]>("inputs => inputs.map(input => input.value)");

            return new EstablishmentSearchFilterState
            {
                SavedToken = await SearchResultsPage.TokenField.InputValueAsync(),
                IsSavedFilterSelected = await SearchResultsPage.SavedFilterOption.IsCheckedAsync(),
                IsSavedFilterAvailable = await SearchResultsPage.SavedFilterOption.IsEnabledAsync(),
                EducationPhaseIds = phaseValues.Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray(),
                ResultCount = await SearchResultsPage.ResultCount.InnerTextAsync()
            };
        }

        public async Task<EstablishmentSearchResults> GetEstablishmentSearchResults(string token)
        {
            await StartBrowser();

            if (await SearchResultsPage.TokenField.CountAsync() > 0 && await SearchResultsPage.TokenField.InputValueAsync() == token)
            {
                await SearchResultsPage.SavedFilterOption.CheckAsync();
                await Expect(SearchResultsPage.SavedFilterOption).ToBeCheckedAsync();
            }
            else
            {
                await SearchResultsPage.OpenFilterAsync(token);
            }

            return await ReadSearchResults();
        }

        public async Task<EstablishmentSearchResults> GetEstablishmentSearchResults(EstablishmentSearchFilter filter)
        {
            await TokenizeEstablishmentSearchFilter(filter);
            return await ReadSearchResults();
        }

        private async Task<EstablishmentSearchResults> ReadSearchResults()
        {
            await WaitForSearchResults();

            var urns = await SearchResultsPage.EstablishmentUrns.AllTextContentsAsync();
            var results = urns.Select(urn => new EstablishmentSearchResult
            {
                Urn = int.Parse(urn.Trim(), CultureInfo.InvariantCulture)
            }).ToArray();

            return new EstablishmentSearchResults { Establishments = results };
        }

        public async Task<T> GetAsync<T>(string url)
        {
            await StartBrowser();

            var response = await BrowserTab.Context.APIRequest.GetAsync(url);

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

            var response = await BrowserTab.GotoAsync(url)
                ?? throw new InvalidOperationException($"No response returned by '{url}'.");

            if (!response.Ok)
            {
                throw new HttpRequestException($"GET '{url}' returned HTTP {response.Status}.");
            }

            return await new HtmlParser().ParseDocumentAsync(await BrowserTab.ContentAsync());
        }

        public async Task<IHtmlDocument> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> formData)
        {
            await StartBrowser();

            var form = BrowserTab.Context.APIRequest.CreateFormData();

            foreach (var field in formData)
            {
                form.Append(field.Key, field.Value);
            }

            var response = await BrowserTab.Context.APIRequest.PostAsync(url, new() { Form = form });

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
                browserTab = null;
            }
        }
    }
}
