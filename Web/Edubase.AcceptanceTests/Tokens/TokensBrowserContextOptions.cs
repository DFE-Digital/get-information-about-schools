using Edubase.AcceptanceTests.Configuration;
using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>Builds the Playwright browser-context options (viewport, base URL, TLS and HTTP credentials) from test settings.</summary>
    internal static class TokensBrowserContextOptions
    {
        internal static BrowserNewContextOptions Create(Settings settings)
        {
            var baseAddress = new Uri(settings.GiasFrontEnd.BaseAddress);
            var options = new BrowserNewContextOptions
            {
                BaseURL = settings.GiasFrontEnd.BaseAddress,
                ViewportSize = new ViewportSize { Width = 1440, Height = 1000 },
                // A local dev site uses a self-signed certificate, so only then are TLS errors tolerated.
                IgnoreHTTPSErrors = settings.UseLocalSignIn && baseAddress.IsLoopback
            };

            var credentials = settings.GiasFrontEnd.HttpAuthModuleCredentials;
            if (!string.IsNullOrEmpty(credentials))
                options.HttpCredentials = ParseHttpCredentials(credentials, baseAddress);

            return options;
        }

        // The setting has the form "username:password"; the password may itself contain colons.
        private static HttpCredentials ParseHttpCredentials(string credentials, Uri baseAddress)
        {
            var separator = credentials.IndexOf(':');
            if (separator < 1)
                throw new InvalidOperationException("HttpAuthModule.Credentials must contain username:password.");

            return new HttpCredentials
            {
                Username = credentials[..separator],
                Password = credentials[(separator + 1)..],
                Origin = baseAddress.GetLeftPart(UriPartial.Authority)
            };
        }
    }
}
