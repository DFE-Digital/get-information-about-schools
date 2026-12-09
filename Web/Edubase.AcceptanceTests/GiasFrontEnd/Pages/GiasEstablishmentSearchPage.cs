using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasEstablishmentSearchPage : GiasPage
    {
        public GiasEstablishmentSearchPage(IPage browserTab) : base(browserTab)
        {
        }

        public async Task OpenAsync()
        {
            await browserTab.GotoAsync(WebRoutes.SearchEstablishment);
        }

        public async Task<GiasEstablishmentSearchResultsPage> SearchAllEstablishments()
        {
            await browserTab.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await browserTab.Locator("#all-search-submit").ClickAsync();
            return new GiasEstablishmentSearchResultsPage(browserTab);
        }
    }
}
