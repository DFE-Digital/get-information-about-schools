using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasNavigation
    {
        private readonly IPage browserTab;

        public GiasNavigation(IPage browserTab)
        {
            this.browserTab = browserTab;
        }

        public ILocator SignInLink => browserTab.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true });
        public ILocator SignOutLink => browserTab.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true });
    }
}
