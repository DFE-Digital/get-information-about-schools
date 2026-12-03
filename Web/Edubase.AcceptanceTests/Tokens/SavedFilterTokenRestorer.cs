using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>
    /// Scenario clean-up: puts the test account's saved filter token back to what it was before the
    /// scenario, so repeated runs do not interfere with each other.
    /// </summary>
    internal sealed class SavedFilterTokenRestorer
    {
        private readonly IBrowserContext context;
        private readonly IPage page;
        private readonly TokensBrowserSignIn signIn;

        internal SavedFilterTokenRestorer(IBrowserContext context, IPage page, TokensBrowserSignIn signIn)
        {
            this.context = context;
            this.page = page;
            this.signIn = signIn;
        }

        /// <param name="originalToken">The token held before the scenario; null or empty means "no saved set".</param>
        internal async Task RestoreAsync(string? originalToken)
        {
            await EnsureSignedInAsync();
            var csrfToken = await ReadAntiForgeryTokenAsync();

            // Posted directly to the API because the UI no longer allows saving an empty set, which
            // some accounts legitimately started with. An empty original is sent as null.
            var response = await context.APIRequest.PostAsync("/api/save-search-token", new()
            {
                DataObject = new { token = string.IsNullOrEmpty(originalToken) ? null : originalToken },
                Headers = new Dictionary<string, string> { ["RequestVerificationToken"] = csrfToken }
            });
            try
            {
                Assert.Equal(204, response.Status);
            }
            finally
            {
                await response.DisposeAsync();
            }

            await page.GotoAsync("/Establishments/Search?SearchType=EstablishmentAll");
            await Expect(page.Locator("#SavedFilterToken")).ToHaveValueAsync(originalToken ?? "");
        }

        // The scenario may have ended signed out (e.g. it logged out and failed before signing back in).
        private async Task EnsureSignedInAsync()
        {
            await page.GotoAsync("/");
            if (await page.Locator("#login-link").IsVisibleAsync())
                await signIn.SignInAsync(page);
        }

        private async Task<string> ReadAntiForgeryTokenAsync()
        {
            var csrfToken = await page.Locator("meta[name='csrf-token']").GetAttributeAsync("content");
            Assert.False(string.IsNullOrWhiteSpace(csrfToken), "Restoring the test account requires the page's anti-forgery token.");
            return csrfToken!;
        }
    }
}
