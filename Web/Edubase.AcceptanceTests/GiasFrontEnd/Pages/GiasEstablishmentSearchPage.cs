using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasEstablishmentSearchPage : GiasPage
    {
        public GiasEstablishmentSearchPage(IPage browserTab) : base(browserTab)
        {
        }

        public ILocator NoMatchError => browserTab.GetByRole(AriaRole.Link, new() { Name = "We could not find any establishments matching your search criteria" });

        public async Task OpenAsync()
        {
            await browserTab.GotoAsync(WebRoutes.SearchEstablishment);
        }

        public async Task<GiasPage> SearchByName(string name)
        {
            await browserTab.Locator("#searchtype-name").CheckAsync();
            await browserTab.Locator("#include-open-establishments-name").UncheckAsync();

            // The autocomplete only loads suggestions on keyup, which FillAsync does not raise, and only shows them while the input has focus.
            await browserTab.Locator("#TextSearchModel_Text").PressSequentiallyAsync(name);

            // The search button is blocked client-side while the autocomplete has no suggestions, so let them load.
            // A name with no matches never produces suggestions, so a timeout here is expected and ignored.
            try
            {
                await browserTab.Locator("#TextSearchModel_Text + ul li").First
                    .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 5_000 });
            }
            catch (TimeoutException)
            {
            }

            await browserTab.Locator("#name-search-submit").ClickAsync();

            var detailsPage = new GiasEstablishmentDetailsPage(browserTab);
            var resultsPage = new GiasEstablishmentSearchResultsPage(browserTab);
            await Expect(detailsPage.Name.Or(resultsPage.ResultsContainer).Or(NoMatchError)).ToBeVisibleAsync();

            if (await detailsPage.Name.IsVisibleAsync())
            {
                return detailsPage;
            }

            if (await NoMatchError.IsVisibleAsync())
            {
                return this;
            }

            return resultsPage;
        }

        public async Task<GiasEstablishmentSearchResultsPage> SearchAllEstablishments()
        {
            await browserTab.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await browserTab.Locator("#all-search-submit").ClickAsync();
            return new GiasEstablishmentSearchResultsPage(browserTab);
        }
    }
}
