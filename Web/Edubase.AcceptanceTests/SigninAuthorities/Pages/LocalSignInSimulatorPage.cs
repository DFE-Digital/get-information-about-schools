using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.SigninAuthorities.Pages
{
    internal sealed class LocalSignInSimulatorPage
    {
        private readonly IPage browserTab;

        public LocalSignInSimulatorPage(IPage browserTab)
        {
            this.browserTab = browserTab;
        }

        public async Task SubmitSignInToGias()
        {
            await browserTab.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        }
    }
}
