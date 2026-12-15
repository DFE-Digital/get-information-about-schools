using System.Net;
using System.Text.RegularExpressions;
using System.Web;
using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.SigninAuthorities;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>
    /// Stands in for the identity provider when testing against a local GIAS site.
    /// It intercepts GIAS's /Account/Login request, and instead of following the redirect to the
    /// (non-existent) local identity provider it serves a small page whose form POSTs a signed SAML
    /// response back to GIAS. The browser therefore still performs a genuine SAML POST.
    /// </summary>
    internal sealed class LocalSignInRoute
    {
        private const string LocalSignInRedirectPrefix = "http://localhost/local-signin";
        private const string AcsPath = "/Saml2/Acs";

        private readonly Settings settings;
        private readonly User user;

        internal LocalSignInRoute(Settings settings, User user)
        {
            this.settings = settings;
            this.user = user;
        }

        /// <summary>Starts intercepting login requests for every page in the browser context.</summary>
        internal Task InstallAsync(IPage page) =>
            page.Context.RouteAsync(new Regex(@"/Account/Login(\?|$)"), HandleLoginRequestAsync);

        private async Task HandleLoginRequestAsync(IRoute route)
        {
            // Chromium does not route the redirect to the local identity provider, so we call GIAS
            // ourselves without following redirects and inspect the Location header instead.
            var loginResponse = await route.FetchAsync(new RouteFetchOptions { MaxRedirects = 0 });

            if (!IsLocalSignInRedirect(loginResponse, out var location))
            {
                // Not a local sign-in redirect, so let the browser see the real response untouched.
                await route.FulfillAsync(new RouteFulfillOptions { Response = loginResponse });
                return;
            }

            var (samlRequest, relayState) = ReadSamlParameters(location);
            var acsUrl = AssertionConsumerServiceUrl();
            var samlResponse = CreateSignedSamlResponse(samlRequest, acsUrl);

            await route.FulfillAsync(new RouteFulfillOptions
            {
                ContentType = "text/html",
                Body = BuildAutoPostPage(acsUrl, samlResponse, relayState)
            });
        }

        private static bool IsLocalSignInRedirect(IAPIResponse response, out string location)
        {
            if (response.Headers.TryGetValue("location", out var value)
                && value.StartsWith(LocalSignInRedirectPrefix, StringComparison.Ordinal))
            {
                location = value;
                return true;
            }

            location = "";
            return false;
        }

        // The redirect URL carries the SAML request and relay state GIAS expects echoed back.
        private static (string SamlRequest, string RelayState) ReadSamlParameters(string location)
        {
            var query = HttpUtility.ParseQueryString(new Uri(location).Query);
            var samlRequest = query["SAMLRequest"] ?? throw new InvalidOperationException("The local sign-in redirect contains no SAML request.");
            var relayState = query["RelayState"] ?? throw new InvalidOperationException("The local sign-in redirect contains no relay state.");
            return (samlRequest, relayState);
        }

        /// <summary>The GIAS endpoint (Assertion Consumer Service) that receives the SAML response.</summary>
        private Uri AssertionConsumerServiceUrl() => new(new Uri(settings.GiasFrontEnd.BaseAddress), AcsPath);

        private string CreateSignedSamlResponse(string samlRequest, Uri acsUrl)
        {
            // The existing simulator already knows how to sign a response. The HttpClient is only
            // needed to construct it; no HTTP requests are sent through it.
            using var signingClient = new HttpClient { BaseAddress = new Uri(settings.GiasFrontEnd.BaseAddress) };
            var signer = new SigninSimulatorOnLocalMachine(signingClient);
            return signer.CreateSamlResponse(user, samlRequest, acsUrl);
        }

        // The page contains one "Sign in" button; the test clicks it to submit the SAML response to GIAS.
        private static string BuildAutoPostPage(Uri acsUrl, string samlResponse, string relayState) =>
            $"<html><body><h1>Local sign-in simulator</h1><form method='post' action='{WebUtility.HtmlEncode(acsUrl.AbsoluteUri)}'>" +
            $"<input type='hidden' name='SAMLResponse' value='{WebUtility.HtmlEncode(samlResponse)}'>" +
            $"<input type='hidden' name='RelayState' value='{WebUtility.HtmlEncode(relayState)}'>" +
            "<button type='submit'>Sign in</button></form></body></html>";
    }
}
