using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasToolsPage : GiasPage
    {
        public GiasToolsPage(IPage browserTab) : base(browserTab)
        {
        }

        public async Task<GiasIndependentSchoolsActionDatesPage> OpenIndependentSchoolsActionDatesPage()
        {
            await Link("View independent schools' next significant action dates").ClickAsync();
            return new GiasIndependentSchoolsActionDatesPage(browserTab);
        }
    }
}
