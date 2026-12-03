using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>Page object for the "My saved filter set" feature on the establishment search screen.</summary>
    internal sealed class SavedFilterSetPanel
    {
        private readonly IPage page;

        internal SavedFilterSetPanel(IPage page)
        {
            this.page = page;
        }

        private ILocator SavedFilterOption => page.GetByLabel("My saved filter set", new() { Exact = true });

        private ILocator TokenField => page.Locator("#SavedFilterToken");

        /// <summary>Switches to the custom filter mode, saves the ticked filters and returns the token GIAS produced.</summary>
        internal async Task<string> SaveCurrentFiltersAsync()
        {
            await page.GetByLabel("Custom set (choose filters below)", new() { Exact = true }).CheckAsync();
            await ClickSaveAndWaitForApiAsync();
            await Expect(page.Locator("#gias-filterset--save-container .gias-filter-save--alert")).ToHaveTextAsync("Filter set saved");
            await Expect(SavedFilterOption).ToBeEnabledAsync();

            var token = await TokenField.InputValueAsync();
            Assert.False(string.IsNullOrWhiteSpace(token), "Saving through the UI must produce a filter token.");
            return token;
        }

        /// <summary>Asserts the saved set is pre-selected and holds the expected token (e.g. straight after signing in).</summary>
        internal async Task ExpectSavedSetSelectedAsync(string expectedToken)
        {
            await Expect(TokenField).ToHaveValueAsync(expectedToken);
            await Expect(SavedFilterOption).ToBeCheckedAsync();
        }

        /// <summary>Asserts the saved set can be chosen, then chooses it and checks the token is still the expected one.</summary>
        internal async Task SelectSavedSetAsync(string expectedToken)
        {
            await Expect(SavedFilterOption).ToBeVisibleAsync();
            await Expect(SavedFilterOption).ToBeEnabledAsync();
            await SavedFilterOption.CheckAsync();
            await Expect(TokenField).ToHaveValueAsync(expectedToken);
            await Expect(SavedFilterOption).ToBeCheckedAsync();
        }

        // The save button POSTs to the API; we wait for that call and make sure it fully completed.
        private async Task ClickSaveAndWaitForApiAsync()
        {
            var response = await page.RunAndWaitForResponseAsync(
                () => page.GetByRole(AriaRole.Button, new() { Name = "Save filter set", Exact = true }).ClickAsync(),
                response => new Uri(response.Url).AbsolutePath == "/api/save-search-token" && response.Request.Method == "POST");
            Assert.True(response.Ok, $"Saving the filter preference returned HTTP {response.Status}.");
            await response.FinishedAsync();
        }
    }
}
