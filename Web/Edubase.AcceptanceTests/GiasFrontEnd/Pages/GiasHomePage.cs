using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasHomePage : GiasPage
    {
        public GiasHomePage(IPage browserTab) : base(browserTab)
        {
        }

        public async Task OpenAsync()
        {
            var response = await browserTab.GotoAsync(WebRoutes.Home)
                ?? throw new InvalidOperationException("Opening the GIAS home page returned no response.");
            if (!response.Ok)
            {
                throw new HttpRequestException($"Opening the GIAS home page returned HTTP {response.Status}.");
            }
        }

        public async Task<GiasToolsPage> OpenToolsPage()
        {
            await Link("Tools").ClickAsync();
            return new GiasToolsPage(browserTab);
        }
    }
}
