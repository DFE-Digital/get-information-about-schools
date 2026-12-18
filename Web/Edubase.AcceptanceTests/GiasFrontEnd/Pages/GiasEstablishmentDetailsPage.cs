using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasEstablishmentDetailsPage : GiasPage
    {
        public GiasEstablishmentDetailsPage(IPage browserTab) : base(browserTab)
        {
        }

        public ILocator Name => browserTab.Locator("#establishment-name");
        public ILocator Urn => browserTab.Locator("#urn-value");
        public ILocator EstablishmentType => browserTab.Locator("#establishment-type");
    }
}
