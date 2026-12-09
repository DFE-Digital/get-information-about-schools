using Edubase.AcceptanceTests.Establishments;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.GiasFrontEnd.Pages
{
    internal sealed class GiasEstablishmentDetailsPage : GiasPage
    {
        public GiasEstablishmentDetailsPage(IPage browserTab) : base(browserTab)
        {
        }

        public ILocator Name => browserTab.Locator("#establishment-name");
        public ILocator EstablishmentType => browserTab.Locator("#establishment-type");

        public async Task<Establishment> ReadEstablishment()
        {
            await Expect(Name).ToBeVisibleAsync();
            await Expect(EstablishmentType).ToBeVisibleAsync();

            return new Establishment
            {
                Name = (await Name.InnerTextAsync()).Trim(),
                TypeName = (await EstablishmentType.InnerTextAsync()).Trim()
            };
        }
    }
}
