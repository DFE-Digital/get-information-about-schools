using System.Web;
using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasEstablishmentSearchResultsPage : GiasPage
    {
        public GiasEstablishmentSearchResultsPage(IPage browserTab) : base(browserTab)
        {
        }

        public ILocator SavedFilterOption => browserTab.GetByLabel("My saved filter set", new() { Exact = true });
        public ILocator CustomFilterOption => browserTab.GetByLabel("Custom set (choose filters below)", new() { Exact = true });
        public ILocator TokenField => browserTab.Locator("#SavedFilterToken");
        public ILocator ResultCount => browserTab.Locator("#results-container #list-count").First;
        public ILocator PendingResults => browserTab.Locator("#results-container.pending-results-update");
        public ILocator ResultsNotification => browserTab.Locator("#results-notification");
        public ILocator EducationPhaseHeading => browserTab.Locator("#option-select-phase-of-education .js-container-head");
        public ILocator SelectedEducationPhases => browserTab.Locator("#option-select-phase-of-education input[name='c']:checked");
        public ILocator CsrfToken => browserTab.Locator("meta[name='csrf-token']");
        public ILocator FilterAlert => browserTab.Locator(".gias-filter-save--alert:not(.hidden)");
        public ILocator EstablishmentUrns => browserTab.Locator("#results-container .result-urn-value");
        public ILocator ResultsContainer => browserTab.Locator("#results-container");
        public ILocator NoResultsMessage => ResultsContainer.GetByText("There are no results for your search.", new() { Exact = false });
        public string? CurrentFilterToken => HttpUtility.ParseQueryString(new Uri(browserTab.Url).Query)["tok"];

        public async Task<GiasEstablishmentDetailsPage> OpenEstablishment(string name)
        {
            await ResultsContainer.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
            return new GiasEstablishmentDetailsPage(browserTab);
        }

        public ILocator EducationPhase(int phaseId) => browserTab.Locator($"#option-select-phase-of-education input[value='{phaseId}']");

        public async Task OpenQueryAsync(string query)
        {
            await browserTab.GotoAsync($"/Establishments/Search?{query}");
        }

        public Task OpenFilterAsync(string token)
        {
            return OpenQueryAsync($"tok={Uri.EscapeDataString(token)}");
        }
    }
}
