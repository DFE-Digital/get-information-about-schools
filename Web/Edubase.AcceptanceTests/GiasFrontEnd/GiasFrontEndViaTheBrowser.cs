using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.SigninAuthorities.Pages;
using Edubase.AcceptanceTests.Tokens;
using Edubase.AcceptanceTests.Users;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.GiasFrontEnd
{
    internal sealed class GiasFrontEndViaTheBrowser : IGiasFrontEnd, IDisposable
    {
        private readonly Settings settings;
        private IPlaywright? playwright;
        private IBrowser? browser;
        private IPage? browserTab;

        public GiasFrontEndViaTheBrowser(Settings settings)
        {
            this.settings = settings;
        }

        private IPage BrowserTab => browserTab ?? throw new InvalidOperationException("The browser has not been started.");
        private GiasNavigation GiasNavigation => new(BrowserTab);
        private GiasHomePage HomePage => new(BrowserTab);
        private GiasEstablishmentSearchPage SearchPage => new(BrowserTab);
        private AzureSignInSimulatorPage AzureSimulatorPage => new(BrowserTab);
        private LocalSignInSimulatorPage LocalSimulatorPage => new(BrowserTab);

        private async Task StartBrowser()
        {
            if (browserTab != null)
            {
                return;
            }

            playwright = await Playwright.CreateAsync();

            browser = await playwright.Chromium.LaunchAsync();

            var baseAddress = new Uri(settings.GiasFrontEnd.BaseAddress);

            var options = new BrowserNewContextOptions
            {
                BaseURL = settings.GiasFrontEnd.BaseAddress,
                ViewportSize = new ViewportSize { Width = 1440, Height = 1000 },
                IgnoreHTTPSErrors = settings.UseLocalSignIn && baseAddress.IsLoopback,
                HttpCredentials = new HttpCredentials
                {
                    Username = settings.GiasFrontEnd.HttpAuthModuleUserName,
                    Password = settings.GiasFrontEnd.HttpAuthModulePassword,
                    Origin = baseAddress.GetLeftPart(UriPartial.Authority)
                }
            };

            var context = await browser.NewContextAsync(options);

            context.SetDefaultTimeout(30_000);

            browserTab = await context.NewPageAsync();
        }

        public async Task<GiasHomePage> OpenHomePage()
        {
            await StartBrowser();
            var homePage = HomePage;
            await homePage.OpenAsync();
            return homePage;
        }

        public async Task<GiasEstablishmentSearchPage> OpenEstablishmentSearchPage()
        {
            await StartBrowser();
            var searchPage = SearchPage;
            await searchPage.OpenAsync();
            return searchPage;
        }

        public async Task SignIn(User user)
        {
            await StartBrowser();

            if (settings.UseLocalSignIn)
            {
                await BrowserTab.Context.UnrouteAsync(new System.Text.RegularExpressions.Regex(@"/Account/Login(\?|$)"));

                await new LocalSignInRoute(settings, user).InstallAsync(BrowserTab);
            }

            if (BrowserTab.Url == "about:blank")
            {
                await OpenHomePage();
            }

            await GiasNavigation.SignInLink.ClickAsync();

            if (settings.UseLocalSignIn)
            {
                await LocalSimulatorPage.SubmitSignInToGias();
            }
            else
            {
                var assertionConsumerServiceUrl = new Uri(new Uri(settings.GiasFrontEnd.BaseAddress), "/Saml2/Acs");
                await AzureSimulatorPage.SubmitSignInToGias(user, assertionConsumerServiceUrl);
            }

            await Expect(GiasNavigation.SignOutLink)
                .ToBeVisibleAsync(new() { Timeout = 60_000 });
        }

        public async Task SignOut()
        {
            await GiasNavigation.SignOutLink.ClickAsync();
        }

        public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (browser != null)
                {
                    await browser.CloseAsync();
                }
            }
            finally
            {
                playwright?.Dispose();
                browser = null;
                playwright = null;
                browserTab = null;
            }
        }
    }
}
