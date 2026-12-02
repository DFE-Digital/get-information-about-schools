using System.Net;
using System.Text.RegularExpressions;
using System.Web;
using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.SigninAuthorities;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.Tokens
{
    internal sealed class TokensBrowserSignIn
    {
        private readonly Settings settings;
        private readonly User user;

        internal TokensBrowserSignIn(Settings settings, User user)
        {
            this.settings = settings;
            this.user = user;
        }

        internal async Task ConfigureAsync(IPage page)
        {
            if (!settings.UseLocalSignIn)
                return;

            // Only the local identity provider is simulated; GIAS receives a real browser SAML POST.
            // Chromium does not route the redirect to the local identity provider, so the login response is inspected instead.
            await page.Context.RouteAsync(new Regex(@"/Account/Login(\?|$)"), async route =>
            {
                var loginResponse = await route.FetchAsync(new RouteFetchOptions { MaxRedirects = 0 });
                if (!loginResponse.Headers.TryGetValue("location", out var location) || !location.StartsWith("http://localhost/local-signin", StringComparison.Ordinal))
                {
                    await route.FulfillAsync(new RouteFulfillOptions { Response = loginResponse });
                    return;
                }

                var query = HttpUtility.ParseQueryString(new Uri(location).Query);
                var request = query["SAMLRequest"] ?? throw new InvalidOperationException("The local sign-in redirect contains no SAML request.");
                var relayState = query["RelayState"] ?? throw new InvalidOperationException("The local sign-in redirect contains no relay state.");
                var acs = new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs");

                // Reuse the existing signer without sending any HttpClient requests.
                using var signingClient = new HttpClient { BaseAddress = new Uri(settings.GiasFrontEnd.BaseAddress) };
                var signer = new SigninSimulatorOnLocalMachine(signingClient);
                var response = signer.CreateSamlResponse(user, request, acs);
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    ContentType = "text/html",
                    Body = $"<html><body><h1>Local sign-in simulator</h1><form method='post' action='{WebUtility.HtmlEncode(acs.AbsoluteUri)}'>" +
                           $"<input type='hidden' name='SAMLResponse' value='{WebUtility.HtmlEncode(response)}'>" +
                           $"<input type='hidden' name='RelayState' value='{WebUtility.HtmlEncode(relayState)}'>" +
                           "<button type='submit'>Sign in</button></form></body></html>"
                });
            });
        }

        internal async Task SignInAsync(IPage page)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).ClickAsync();
            if (settings.UseLocalSignIn)
            {
                await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
            }
            else
            {
                await Expect(page.Locator("#login")).ToBeVisibleAsync();
                await page.GetByRole(AriaRole.Link, new() { Name = "Show details", Exact = true }).ClickAsync();
                await page.Locator("#AssertionModel_NameId").FillAsync(user.NameId);
                await page.Locator("#AssertionModel_AssertionConsumerServiceUrl").FillAsync(new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs").AbsoluteUri);
                await page.Locator("#AssertionModel_Audience").FillAsync("http://edubase.gov");
                await page.Locator("#binding_post").CheckAsync();
                while (await page.Locator(".attribute-row").CountAsync() > 0)
                    await page.Locator(".attribute-row .remove-attribute").First.ClickAsync();
                foreach (var type in new[] { "http://www.edubase.gov.uk/SAUserId", "urn:oid:2.5.4.45" })
                {
                    await page.GetByRole(AriaRole.Button, new() { Name = "Add attribute", Exact = true }).ClickAsync();
                    var row = page.Locator(".attribute-row").Last;
                    await row.Locator("input.attribute-type").FillAsync(type);
                    await row.Locator("input.attribute-value").FillAsync(user.AttributeStatementValue);
                }
                await page.Locator("#login").ClickAsync();
            }
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign out", Exact = true })).ToBeVisibleAsync(new() { Timeout = 60_000 });
        }
    }
}
