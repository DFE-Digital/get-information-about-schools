using System.Globalization;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>The establishment URNs returned by a search, and the total GIAS reported for it.</summary>
    internal sealed record SearchSnapshot(int Total, string[] Urns);

    /// <summary>
    /// Page object for the GIAS establishment search screen: opening it, ticking filters,
    /// waiting for the results to refresh, and reading back what is selected and returned.
    /// </summary>
    internal sealed class EstablishmentSearchPage
    {
        private const string UrnSelector = "#results-container .result-urn-value";

        private readonly IPage page;

        internal EstablishmentSearchPage(IPage page)
        {
            this.page = page;
        }

        /// <summary>Opens the home page and declines analytics cookies if the banner is shown.</summary>
        internal async Task OpenHomePageAsync()
        {
            await page.GotoAsync("/");
            var rejectCookies = page.GetByRole(AriaRole.Button, new() { Name = "Reject analytics cookies", Exact = true });
            if (await rejectCookies.IsVisibleAsync())
            {
                await rejectCookies.ClickAsync();
                await page.GetByRole(AriaRole.Button, new() { Name = "Hide this message", Exact = true }).ClickAsync();
            }
        }

        /// <summary>Runs an unfiltered "all establishments" search and waits for the results page.</summary>
        internal async Task OpenAllEstablishmentsAsync()
        {
            await page.GotoAsync("/Search?SelectedTab=Establishments");
            await page.GetByLabel("All establishments", new() { Exact = true }).CheckAsync();
            await page.Locator("#include-open-establishments-all").UncheckAsync();
            await page.Locator("#all-search-submit").ClickAsync();
            await Expect(page.Locator("#search-results-establishments")).ToBeVisibleAsync();
            await Expect(page.Locator("#sortby-selector")).ToHaveValueAsync("a");
        }

        internal Task<string> ReadSavedFilterTokenAsync() => page.Locator("#SavedFilterToken").InputValueAsync();

        internal Task ChooseOpenEstablishmentsAsync() =>
            RefreshResultsAfterAsync(() => page.GetByLabel("Open establishments", new() { Exact = true }).CheckAsync());

        internal Task ChooseAllEstablishmentsAsync() =>
            RefreshResultsAfterAsync(() => page.GetByLabel("All establishments", new() { Exact = true }).CheckAsync());

        /// <summary>
        /// Ticks one checkbox inside a collapsible filter group, expanding the group first if needed,
        /// and waits for the results to refresh.
        /// </summary>
        internal async Task CheckFilterAsync(string groupSelector, string label)
        {
            var group = page.Locator(groupSelector);
            var checkbox = group.GetByLabel(label, new() { Exact = true });
            if (!await checkbox.IsVisibleAsync())
                await group.Locator(".js-container-head").ClickAsync();
            await RefreshResultsAfterAsync(() => checkbox.CheckAsync());
            await Expect(checkbox).ToBeCheckedAsync();
        }

        /// <summary>Returns every ticked filter as a sorted, de-duplicated "name=value" list, for easy comparison.</summary>
        internal Task<string[]> ReadSelectedFiltersAsync() => page
            .Locator("#filter-form input[type='checkbox'][name]:checked")
            .EvaluateAllAsync<string[]>("elements => [...new Set(elements.map(element => `${element.name}=${element.value}`))].sort()");

        /// <summary>Asserts that results are showing and the sort order is the default ("a").</summary>
        internal async Task ExpectResultsShownWithDefaultSortAsync()
        {
            await Expect(page.Locator("#search-results-establishments")).ToBeVisibleAsync();
            await Expect(page.Locator("#sortby-selector")).ToHaveValueAsync("a");
        }

        internal Task ExpectAtLeastOneResultAsync() => Expect(page.Locator(UrnSelector).First).ToBeVisibleAsync();

        /// <summary>
        /// Walks every results page, collecting the URNs, and checks the list is complete and free of
        /// duplicates. Afterwards the browser is returned to the first results page.
        /// </summary>
        internal async Task<SearchSnapshot> ReadAllResultsAsync()
        {
            await ExpectAtLeastOneResultAsync();
            var firstPageUrl = page.Url;
            var total = await ReadAdvertisedTotalAsync();

            var urns = new List<string>();
            while (true)
            {
                urns.AddRange(await ReadUrnsOnCurrentPageAsync());
                Assert.True(urns.Count <= total, "Pagination returned more establishments than the advertised result count.");
                if (!await TryGoToNextPageAsync())
                    break;
            }

            Assert.Equal(total, urns.Count);
            Assert.Equal(total, urns.Distinct().Count());

            if (page.Url != firstPageUrl)
                await page.GotoAsync(firstPageUrl);
            return new SearchSnapshot(total, urns.ToArray());
        }

        private async Task<int> ReadAdvertisedTotalAsync()
        {
            var total = int.Parse(await page.Locator("#results-container #list-count").First.InnerTextAsync(), CultureInfo.InvariantCulture);
            Assert.True(total > 0, "The chosen filters must return establishments to make this scenario meaningful.");
            return total;
        }

        private async Task<IEnumerable<string>> ReadUrnsOnCurrentPageAsync() =>
            (await page.Locator(UrnSelector).AllTextContentsAsync()).Select(urn => urn.Trim());

        // Returns false when there is no "Next page" link, i.e. we are on the last page.
        private async Task<bool> TryGoToNextPageAsync()
        {
            var next = page.GetByRole(AriaRole.Link, new() { Name = "Next page", Exact = true }).First;
            if (await next.CountAsync() == 0)
                return false;

            var previousUrl = page.Url;
            await next.ClickAsync();
            await page.WaitForLoadStateAsync(LoadState.Load);
            Assert.NotEqual(previousUrl, page.Url);
            await ExpectAtLeastOneResultAsync();
            return true;
        }

        /// <summary>
        /// Performs a user action that triggers an AJAX results refresh, then waits until the refresh has
        /// finished and the page is interactive again.
        /// </summary>
        private async Task RefreshResultsAfterAsync(Func<Task> action)
        {
            var response = await page.RunAndWaitForResponseAsync(action, response =>
                new Uri(response.Url).AbsolutePath.EndsWith("/Search/results-js", StringComparison.OrdinalIgnoreCase));
            Assert.True(response.Ok, $"Updating search results returned HTTP {response.Status}.");

            await Expect(page.Locator("#results-notification")).ToContainTextAsync("Search results loaded.");
            await Expect(page.Locator("#results-container.pending-results-update")).ToHaveCountAsync(0);
            await Expect(page.Locator("#sortby-selector")).ToBeEnabledAsync();
        }
    }
}
