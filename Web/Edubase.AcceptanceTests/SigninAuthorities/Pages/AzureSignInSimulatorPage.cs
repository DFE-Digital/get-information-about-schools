using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.SigninAuthorities.Pages
{
    internal sealed class AzureSignInSimulatorPage
    {
        private readonly IPage browserTab;

        public AzureSignInSimulatorPage(IPage browserTab)
        {
            this.browserTab = browserTab;
        }

        private ILocator ShowDetailsLink => browserTab.GetByRole(AriaRole.Link, new() { Name = "Show details", Exact = true });
        private ILocator NameIdField => browserTab.Locator("#AssertionModel_NameId");
        private ILocator AssertionConsumerServiceUrlField => browserTab.Locator("#AssertionModel_AssertionConsumerServiceUrl");
        private ILocator AudienceField => browserTab.Locator("#AssertionModel_Audience");
        private ILocator HttpPostOption => browserTab.Locator("#binding_post");
        private ILocator AttributeRows => browserTab.Locator(".attribute-row");
        private ILocator AddAttributeButton => browserTab.GetByRole(AriaRole.Button, new() { Name = "Add attribute", Exact = true });
        private ILocator SubmitButton => browserTab.Locator("#login");

        public async Task SubmitSignInToGias(User user, Uri assertionConsumerServiceUrl)
        {
            await ShowDetailsLink.ClickAsync();
            await NameIdField.FillAsync(user.UserName);
            await AssertionConsumerServiceUrlField.FillAsync(assertionConsumerServiceUrl.AbsoluteUri);
            await AudienceField.FillAsync("http://edubase.gov");
            await HttpPostOption.CheckAsync();

            while (await AttributeRows.CountAsync() > 0)
            {
                await AttributeRows.Locator(".remove-attribute").First.ClickAsync();
            }

            foreach (var samlAttributeType in new[] { "http://www.edubase.gov.uk/SAUserId", "urn:oid:2.5.4.45" })
            {
                await AddAttributeButton.ClickAsync();
                var azureSimulatorAttributeRow = AttributeRows.Last;
                var azureSimulatorAttributeTypeField = azureSimulatorAttributeRow.Locator("input.attribute-type");
                var azureSimulatorAttributeValueField = azureSimulatorAttributeRow.Locator("input.attribute-value");

                await azureSimulatorAttributeTypeField.FillAsync(samlAttributeType);
                await azureSimulatorAttributeValueField.FillAsync(user.SaUserId);
            }

            await SubmitButton.ClickAsync();
        }
    }
}
