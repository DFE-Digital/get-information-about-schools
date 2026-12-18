using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal abstract class GiasPage
    {
        protected readonly IPage browserTab;

        protected GiasPage(IPage browserTab)
        {
            this.browserTab = browserTab;
        }

        public ILocator PageHeading => browserTab.GetByRole(AriaRole.Heading, new() { Level = 1 });
        public ILocator Link(string name) => browserTab.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
        public ILocator Button(string name) => browserTab.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
        public ILocator Heading(string name) => browserTab.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true });
    }
}
