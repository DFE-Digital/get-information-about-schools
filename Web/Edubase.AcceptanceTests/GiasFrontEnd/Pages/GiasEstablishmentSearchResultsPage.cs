using System.Globalization;
using System.Web;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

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
        public ILocator FilterAlert => browserTab.Locator(".gias-filter-save--alert:not(.hidden)");
        public ILocator EstablishmentUrns => browserTab.Locator("#results-container .result-urn-value");
        public ILocator ResultsContainer => browserTab.Locator("#results-container");
        public string? CurrentFilterToken => HttpUtility.ParseQueryString(new Uri(browserTab.Url).Query)["tok"];
        public ILocator EducationPhase(int phaseId) => browserTab.Locator($"#option-select-phase-of-education input[value='{phaseId}']");

        public async Task<int> GetResultCount()
        {
            await WaitForResults();
            var countText = await ResultCount.InnerTextAsync();
            if (!int.TryParse(countText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
            {
                throw new InvalidOperationException($"Could not parse establishment result count '{countText}'.");
            }

            return count;
        }

        public async Task WaitForResults()
        {
            await Expect(PendingResults).ToHaveCountAsync(0);
            await Expect(ResultCount).ToBeVisibleAsync();
        }

        public async Task<string> FilterByEducationPhases(IEnumerable<int> phaseIds)
        {
            await WaitForResults();
            await EducationPhaseHeading.ClickAsync();

            foreach (var phaseId in phaseIds.Distinct())
            {
                var response = await browserTab.RunAndWaitForResponseAsync(
                    () => EducationPhase(phaseId).CheckAsync(),
                    response => response.Url.Contains("/Search/results-js", StringComparison.OrdinalIgnoreCase));

                if (!response.Ok)
                {
                    throw new HttpRequestException($"Filtering search results returned HTTP {response.Status}.");
                }

                await Expect(ResultsNotification).ToContainTextAsync("Search results loaded.");
                await WaitForResults();
            }

            return CurrentFilterToken
                ?? throw new InvalidOperationException("The search page contains no filter token.");
        }

        public async Task SaveFilterSet(string token)
        {
            if (CurrentFilterToken != token)
            {
                await OpenFilterAsync(token);
            }

            await CustomFilterOption.CheckAsync();

            var response = await browserTab.RunAndWaitForResponseAsync(
                () => Button("Save filter set").ClickAsync(),
                response => response.Url.Contains("/api/save-search-token", StringComparison.OrdinalIgnoreCase));

            if (!response.Ok)
            {
                throw new HttpRequestException($"Saving the filter set returned HTTP {response.Status}.");
            }

            await Expect(FilterAlert).ToHaveTextAsync("Filter set saved");
            await Expect(TokenField).ToHaveValueAsync(token);
        }

        public async Task ApplySavedFilterSet(string token)
        {
            if (await TokenField.CountAsync() > 0 && await TokenField.InputValueAsync() == token)
            {
                await SavedFilterOption.CheckAsync();
                await Expect(SavedFilterOption).ToBeCheckedAsync();
            }
            else
            {
                await OpenFilterAsync(token);
            }

            await WaitForResults();
        }

        public async Task DeleteSavedFilterSet(string token)
        {
            await OpenFilterAsync(token);

            var response = await browserTab.RunAndWaitForResponseAsync(
                () => Button("Delete my saved filter set").ClickAsync(),
                response => response.Url.Contains("/api/save-search-token", StringComparison.OrdinalIgnoreCase));

            if (!response.Ok)
            {
                throw new HttpRequestException($"Deleting the filter set returned HTTP {response.Status}.");
            }

            await Expect(FilterAlert).ToHaveTextAsync("Filter set deleted");
        }

        public async Task ExpectEducationPhasesSelected(IReadOnlyCollection<int> phaseIds)
        {
            await Expect(SelectedEducationPhases).ToHaveCountAsync(phaseIds.Count);

            foreach (var phaseId in phaseIds)
            {
                await Expect(EducationPhase(phaseId)).ToBeCheckedAsync();
            }
        }

        public async Task<IReadOnlyList<int>> ReadEstablishmentUrns()
        {
            await WaitForResults();

            var urns = await EstablishmentUrns.AllTextContentsAsync();

            return urns.Select(urn => int.Parse(urn.Trim(), CultureInfo.InvariantCulture)).ToArray();
        }

        public async Task OpenQueryAsync(string query)
        {
            await browserTab.GotoAsync($"/Establishments/Search?{query}");
        }

        public async Task OpenFilterAsync(string token)
        {
            await OpenQueryAsync($"tok={Uri.EscapeDataString(token)}");
        }
    }
}
