using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>
    /// Signs the test user in to GIAS through the browser. There are two modes, chosen by
    /// <see cref="Settings.UseLocalSignIn"/>:
    /// <list type="bullet">
    /// <item>Local: a <see cref="LocalSignInRoute"/> simulates the identity provider and the test just clicks "Sign in".</item>
    /// <item>Remote: the real identity-provider simulator page is driven by filling in its SAML assertion form.</item>
    /// </list>
    /// </summary>
    internal sealed class TokensBrowserSignIn
    {
        private const string Audience = "http://edubase.gov";
        private static readonly string[] AttributeTypes = { "http://www.edubase.gov.uk/SAUserId", "urn:oid:2.5.4.45" };

        private readonly Settings settings;
        private readonly User user;

        internal TokensBrowserSignIn(Settings settings, User user)
        {
            this.settings = settings;
            this.user = user;
        }

        /// <summary>Call once before any navigation. Does nothing unless local sign-in is in use.</summary>
        internal async Task ConfigureAsync(IPage page)
        {
            if (settings.UseLocalSignIn)
                await new LocalSignInRoute(settings, user).InstallAsync(page);
        }

        /// <summary>Performs the full sign-in and waits until GIAS shows the "Sign out" link.</summary>
        internal async Task SignInAsync(IPage page)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).ClickAsync();

            if (settings.UseLocalSignIn)
                await SubmitLocalSignInFormAsync(page);
            else
                await CompleteSimulatorFormAsync(page);

            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true }))
                .ToBeVisibleAsync(new() { Timeout = 60_000 });
        }

        // The page served by LocalSignInRoute has a single "Sign in" button that posts the SAML response.
        private static Task SubmitLocalSignInFormAsync(IPage page) =>
            page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();

        private async Task CompleteSimulatorFormAsync(IPage page)
        {
            await Expect(page.Locator("#login")).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Show details", Exact = true }).ClickAsync();

            await page.Locator("#AssertionModel_NameId").FillAsync(user.NameId);
            await page.Locator("#AssertionModel_AssertionConsumerServiceUrl").FillAsync(AssertionConsumerServiceUrl());
            await page.Locator("#AssertionModel_Audience").FillAsync(Audience);
            await page.Locator("#binding_post").CheckAsync();

            await RemoveDefaultAttributesAsync(page);
            await AddUserAttributesAsync(page);

            await page.Locator("#login").ClickAsync();
        }

        private string AssertionConsumerServiceUrl() =>
            new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs").AbsoluteUri;

        // The simulator pre-populates attribute rows; clear them so only the ones we add are sent.
        private static async Task RemoveDefaultAttributesAsync(IPage page)
        {
            while (await page.Locator(".attribute-row").CountAsync() > 0)
                await page.Locator(".attribute-row .remove-attribute").First.ClickAsync();
        }

        // Each attribute type carries the same value: the identifier GIAS uses to look the user up.
        private async Task AddUserAttributesAsync(IPage page)
        {
            foreach (var type in AttributeTypes)
            {
                await page.GetByRole(AriaRole.Button, new() { Name = "Add attribute", Exact = true }).ClickAsync();
                var row = page.Locator(".attribute-row").Last;
                await row.Locator("input.attribute-type").FillAsync(type);
                await row.Locator("input.attribute-value").FillAsync(user.AttributeStatementValue);
            }
        }
    }
}
