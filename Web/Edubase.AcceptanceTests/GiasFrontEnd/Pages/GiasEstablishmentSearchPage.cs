using System.Web;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasEstablishmentSearchPage : GiasPage
    {
        public GiasEstablishmentSearchPage(IPage browserTab) : base(browserTab)
        {
        }

        public ILocator NoMatchError => browserTab.GetByRole(AriaRole.Link, new() { Name = "We could not find any establishments matching your search criteria", Exact = true });
        public ILocator NotFoundIndicator => NoMatchError.Or(browserTab.GetByRole(AriaRole.Link,
            new() { Name = "We couldn't find any establishments at that location", Exact = true }));

        public async Task OpenAsync()
        {
            await browserTab.GotoAsync(WebRoutes.SearchEstablishment);
            await DismissDataStatusModalAsync();
        }

        public async Task SelectSearchType(string searchBy)
        {
            var selector = searchBy switch
            {
                "name" or "URN" => "#searchtype-name",
                "location" => "#searchtype-location",
                "local authority" => "#searchtype-la",
                "all establishments" => "#searchtype-all",
                _ => throw new ArgumentException($"Unknown establishment search type: {searchBy}.", nameof(searchBy))
            };

            await browserTab.Locator(selector).CheckAsync();
        }

        public async Task SetOpenSchoolsOnly(string searchBy, bool openOnly)
        {
            var selector = searchBy switch
            {
                "name" or "URN" => "#include-open-establishments-name",
                "location" => "#include-open-establishments-location",
                "local authority" => "#include-open-establishments-la",
                "all establishments" => "#include-open-establishments-all",
                _ => throw new ArgumentException($"Unknown establishment search type: {searchBy}.", nameof(searchBy))
            };

            await browserTab.Locator(selector).SetCheckedAsync(openOnly);
        }

        // The data status summary modal can appear on load and blocks pointer events on the page.
        private async Task DismissDataStatusModalAsync()
        {
            var modal = browserTab.Locator("#gias-modal");
            try
            {
                await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 3_000 });
            }
            catch (TimeoutException)
            {
                return;
            }

            await browserTab.Locator("#gias-modal-close").ClickAsync();
            await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        }

        public async Task SetSearchValue(string searchBy, string value)
        {
            switch (searchBy)
            {
                case "name":
                    await LoadSuggestionsAsync("#TextSearchModel_Text", value, "/search/suggest");
                    break;
                case "URN":
                    await browserTab.Locator("#TextSearchModel_Text").FillAsync(value);
                    break;
                case "location":
                    if (await LoadSuggestionsAsync("#LocationSearchModel_Text", value, "/search/suggestplace"))
                    {
                        await browserTab.Locator("#LocationSearchModel_Text + ul li").First.ClickAsync();
                    }
                    break;
                case "local authority":
                    await browserTab.Locator("#LocalAuthorityToAdd").PressSequentiallyAsync(value);
                    await browserTab.Locator("#LocalAuthorityToAdd + ul").GetByText(value, new() { Exact = true }).ClickAsync();
                    break;
                case "all establishments" when string.IsNullOrEmpty(value):
                    break;
                case "all establishments":
                    throw new ArgumentException("An all-establishments search does not accept a search value.", nameof(value));
                default:
                    throw new ArgumentException($"Unknown establishment search type: {searchBy}.", nameof(searchBy));
            }
        }

        public async Task<GiasPage> ClickSearchButton(string searchBy)
        {
            if (searchBy == "all establishments")
            {
                await browserTab.Locator("#all-search-submit").ClickAsync();
                var resultsPage = new GiasEstablishmentSearchResultsPage(browserTab);
                await Expect(resultsPage.ResultsContainer).ToBeVisibleAsync();
                return resultsPage;
            }

            var submitSelector = searchBy switch
            {
                "name" or "URN" => "#name-search-submit",
                "location" => "#location-search-submit",
                "local authority" => "#la-search-submit",
                _ => throw new ArgumentException($"Unknown establishment search type: {searchBy}.", nameof(searchBy))
            };

            return await SubmitAndWaitForResultsAsync(submitSelector);
        }

        private async Task<bool> LoadSuggestionsAsync(string inputSelector, string value, string endpoint)
        {
            // FillAsync does not raise the keyup event that loads suggestions.
            var response = await browserTab.RunAndWaitForResponseAsync(
                () => browserTab.Locator(inputSelector).PressSequentiallyAsync(value),
                response => new Uri(response.Url).AbsolutePath.Equals(endpoint, StringComparison.OrdinalIgnoreCase)
                    && HttpUtility.ParseQueryString(new Uri(response.Url).Query)["text"] == value);

            if (!response.Ok)
            {
                throw new HttpRequestException($"Loading suggestions from {endpoint} returned HTTP {response.Status}.");
            }

            var suggestions = await response.JsonAsync()
                ?? throw new InvalidOperationException($"No suggestion data was returned from {endpoint}.");
            if (suggestions.GetArrayLength() == 0)
            {
                return false;
            }

            await Expect(browserTab.Locator($"{inputSelector} + ul li").First).ToBeVisibleAsync();
            return true;
        }

        private async Task<GiasPage> SubmitAndWaitForResultsAsync(string submitSelector)
        {
            await browserTab.Locator(submitSelector).ClickAsync();

            var detailsPage = new GiasEstablishmentDetailsPage(browserTab);
            var resultsPage = new GiasEstablishmentSearchResultsPage(browserTab);
            await Expect(detailsPage.Name.Or(resultsPage.ResultsContainer).Or(NotFoundIndicator)).ToBeVisibleAsync();

            if (await detailsPage.Name.IsVisibleAsync())
            {
                return detailsPage;
            }

            return await resultsPage.ResultsContainer.IsVisibleAsync() ? resultsPage : this;
        }

        public async Task<GiasEstablishmentSearchResultsPage> SearchAllEstablishments(bool openOnly = true)
        {
            await browserTab.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await browserTab.Locator("#include-open-establishments-all").SetCheckedAsync(openOnly);
            await browserTab.Locator("#all-search-submit").ClickAsync();

            var resultsPage = new GiasEstablishmentSearchResultsPage(browserTab);
            await Expect(resultsPage.ResultsContainer).ToBeVisibleAsync();
            return resultsPage;
        }
    }
}
