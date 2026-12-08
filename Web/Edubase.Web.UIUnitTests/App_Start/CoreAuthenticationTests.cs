using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Edubase.Data.Entity;
using Edubase.Data.Repositories;
using Edubase.Services.Security;
using Edubase.Services.Texuna;
using Edubase.Web.UI.App_Start;
using Edubase.Web.UI.Controllers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Sustainsys.Saml2;
using Sustainsys.Saml2.AspNetCore2;
using Sustainsys.Saml2.Metadata;
using Sustainsys.Saml2.Saml2P;
using Xunit;

namespace Edubase.Web.UIUnitTests.App_Start;

public class CoreAuthenticationTests
{
    [Theory]
    [InlineData("AuthenticationMode", "unknown")]
    [InlineData("ApplicationIdpEntityId", "")]
    [InlineData("MetadataLocation", "")]
    [InlineData("MetadataLocation", "http://idp.invalid/Metadata")]
    [InlineData("ExternalAuthDefaultCallbackUrl", "https://site.invalid/")]
    [InlineData("ExternalAuthDefaultCallbackUrl", "http://site.invalid/Account/ExternalLoginCallback")]
    [InlineData("PublicOrigin", "https://other.invalid")]
    public void InvalidAuthenticationSettingsFailExplicitly(string key, string value)
    {
        var values = Settings("SecureAccess");
        values[key] = value;

        Assert.Throws<InvalidOperationException>(() => new CoreAuthenticationSettings(Configuration(values)));
    }

    [Theory]
    [InlineData("custom-saml")]
    [InlineData("Cookies")]
    [InlineData("ExternalCookie")]
    public async Task SamlRegistrationAndLoginUseFixedSchemeRegardlessOfRetiredSetting(string retiredValue)
    {
        var values = Settings("SecureAccess");
        values["ExternalAuthenticationScheme"] = retiredValue;
        var configuration = Configuration(values);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddWebUiAuthentication(configuration, TimeSpan.FromMinutes(59));
        using var provider = services.BuildServiceProvider();
        var schemes = await provider.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();
        var saml = Assert.Single(schemes.Where(x => x.HandlerType == typeof(Saml2Handler)));
        Assert.Equal("Saml2", saml.Name);
        var url = new Mock<IUrlHelper>();
        url.Setup(x => x.Action(It.IsAny<Microsoft.AspNetCore.Mvc.Routing.UrlActionContext>())).Returns("/Account/ExternalLoginCallback");
        var controller = new AccountController(null, null, null, provider.GetRequiredService<CoreAuthenticationSettings>(), NullLogger<AccountController>.Instance)
        {
            Url = url.Object
        };

        var challenge = Assert.IsType<Microsoft.AspNetCore.Mvc.ChallengeResult>(controller.Login("/"));

        Assert.Equal("Saml2", Assert.Single(challenge.AuthenticationSchemes));
        Assert.Equal("/Account/ExternalLoginCallback", challenge.Properties.RedirectUri);
    }

    [Fact]
    public async Task DisabledAuthenticationRetainsAnonymousStartupButDoesNotLoopOnLogin()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddWebUiAuthentication(Configuration(new()), TimeSpan.FromMinutes(59));
        using var provider = services.BuildServiceProvider();
        var schemes = provider.GetRequiredService<IAuthenticationSchemeProvider>();

        Assert.Null(await schemes.GetSchemeAsync("Saml2"));
        var settings = provider.GetRequiredService<CoreAuthenticationSettings>();
        var controller = new AccountController(null, null, null, settings, NullLogger<AccountController>.Instance);
        var response = Assert.IsType<ObjectResult>(controller.Login("/"));
        Assert.Equal(503, response.StatusCode);
        Assert.Equal("Sign-in is not configured for this environment.", response.Value);
        var cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get("Cookies");
        Assert.Equal(".AspNet.ApplicationCookie", cookie.Cookie.Name);
        Assert.Equal(TimeSpan.FromMinutes(59), cookie.ExpireTimeSpan);
        Assert.Equal(CookieSecurePolicy.Always, cookie.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Lax, cookie.Cookie.SameSite);
        Assert.True(cookie.SlidingExpiration);
        var external = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get("ExternalCookie");
        Assert.Equal(TimeSpan.FromMinutes(5), external.ExpireTimeSpan);
        Assert.False(external.SlidingExpiration);
        Assert.Equal(CookieSecurePolicy.Always, external.Cookie.SecurePolicy);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void SimulatorIsRejectedOutsideDevelopment(string environmentName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(x => x.EnvironmentName).Returns(environmentName);
        services.AddSingleton(environment.Object);
        var values = Settings("Simulator");
        values["SASimulatorUri"] = "https://simulator.invalid/";
        services.AddWebUiAuthentication(Configuration(values), TimeSpan.FromMinutes(59));
        using var provider = services.BuildServiceProvider();

        var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IOptionsMonitor<Saml2Options>>().Get("Saml2"));
        Assert.Contains("Development", exception.Message);
    }

    [Theory]
    [InlineData("SecureAccess", "home")]
    [InlineData("Simulator", "home")]
    [InlineData("SecureAccess", "establishment")]
    [InlineData("Simulator", "mat")]
    [InlineData("SecureAccess", "saved")]
    public async Task CallbackUsesExternalTicketConvertsClaimsLoadsRolesAndPreservesLandingPrecedence(string mode, string landing)
    {
        var values = Settings(mode);
        values["SASimulatorUri"] = "https://simulator.invalid/";
        var settings = new CoreAuthenticationSettings(Configuration(values));
        var externalIdentity = new ClaimsIdentity(new[]
        {
            new Claim(mode == "Simulator" ? "http://www.edubase.gov.uk/SAUserId" : "urn:oid:2.5.4.45", "backend-user"),
            new Claim(ClaimTypes.NameIdentifier, "not-the-backend-id"),
            new Claim(ClaimTypes.Role, "untrusted-external-role")
        }, "Saml2");
        var authentication = new Mock<IAuthenticationService>(MockBehavior.Strict);
        authentication.Setup(x => x.AuthenticateAsync(It.IsAny<HttpContext>(), "ExternalCookie"))
            .ReturnsAsync(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(externalIdentity), "ExternalCookie")));
        ClaimsPrincipal signedIn = null;
        authentication.Setup(x => x.SignOutAsync(It.IsAny<HttpContext>(), "ExternalCookie", It.IsAny<AuthenticationProperties>())).Returns(Task.CompletedTask);
        authentication.Setup(x => x.SignInAsync(It.IsAny<HttpContext>(), "Cookies", It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties>()))
            .Callback<HttpContext, string, ClaimsPrincipal, AuthenticationProperties>((_, _, principal, _) => signedIn = principal).Returns(Task.CompletedTask);
        var security = new Mock<ISecurityService>(MockBehavior.Strict);
        var roles = landing == "mat" ? new[] { EdubaseRoles.EDUBASE_GROUP_MAT } : new[] { EdubaseRoles.ESTABLISHMENT };
        security.Setup(x => x.GetRolesAsync(It.Is<IPrincipal>(p => p.GetUserId() == "backend-user"))).ReturnsAsync(roles);
        if (landing != "saved")
        {
            if (landing == "mat") security.Setup(x => x.GetMyMATUId(It.IsAny<IPrincipal>())).ReturnsAsync(1234);
            else security.Setup(x => x.GetMyEstablishmentUrn(It.IsAny<IPrincipal>())).ReturnsAsync(landing == "establishment" ? 100001 : null);
        }
        var preferences = new Mock<IUserPreferenceRepository>(MockBehavior.Strict);
        preferences.Setup(x => x.GetAsync("backend-user")).ReturnsAsync(landing == "saved" ? new UserPreference { SavedSearchToken = "saved-token" } : null);
        var tokens = new Mock<ITokenRepository>(MockBehavior.Strict);
        if (landing == "saved") tokens.Setup(x => x.GetAsync("saved-token")).ReturnsAsync(new Token());
        var services = new ServiceCollection().AddSingleton(authentication.Object).BuildServiceProvider();
        using (services)
        {
            var http = new DefaultHttpContext { RequestServices = services };
            var controller = new AccountController(security.Object, preferences.Object, tokens.Object, settings, NullLogger<AccountController>.Instance)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, Mock.Of<ITempDataProvider>())
            };
            var url = new Mock<IUrlHelper>();
            url.Setup(x => x.RouteUrl(It.IsAny<Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext>())).Returns("/Establishments/Search");
            controller.Url = url.Object;

            var result = await controller.ExternalLoginCallback("https://untrusted.invalid/");

            Assert.Equal("backend-user", signedIn.GetUserId());
            Assert.True(signedIn.Identity.IsAuthenticated);
            Assert.Equal(roles, signedIn.FindAll(ClaimTypes.Role).Select(x => x.Value));
            Assert.False(signedIn.IsInRole("untrusted-external-role"));
            if (landing == "saved") Assert.Equal("/Establishments/Search?tok=saved-token", Assert.IsType<RedirectResult>(result).Url);
            else if (landing == "establishment" || landing == "mat") Assert.Equal(landing == "mat" ? "GroupDetails" : "EstabDetails", Assert.IsType<RedirectToRouteResult>(result).RouteName);
            else Assert.Equal("Home", Assert.IsType<RedirectToActionResult>(result).ControllerName);
            authentication.VerifyAll();
            security.VerifyAll();
            preferences.VerifyAll();
            tokens.VerifyAll();
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("expired")]
    [InlineData("missing-user-id")]
    public async Task InvalidExternalTicketCannotUseApplicationIdentity(string failure)
    {
        var authentication = new Mock<IAuthenticationService>(MockBehavior.Strict);
        var result = failure == "missing" ? AuthenticateResult.NoResult() : AuthenticateResult.Fail("Expired ticket");
        if (failure == "missing-user-id")
        {
            result = AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "not-the-designated-id")
            }, "Saml2")), "ExternalCookie"));
        }
        authentication.Setup(x => x.AuthenticateAsync(It.IsAny<HttpContext>(), "ExternalCookie")).ReturnsAsync(result);
        authentication.Setup(x => x.SignOutAsync(It.IsAny<HttpContext>(), "ExternalCookie", It.IsAny<AuthenticationProperties>())).Returns(Task.CompletedTask);
        using var services = new ServiceCollection().AddSingleton(authentication.Object).BuildServiceProvider();
        var controller = new AccountController(null, null, null, new CoreAuthenticationSettings(Configuration(Settings("SecureAccess"))), NullLogger<AccountController>.Instance)
        {
            Url = Mock.Of<IUrlHelper>(),
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                RequestServices = services,
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "existing-user") }, "Cookies"))
            } }
        };

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.ExternalLoginCallback("/"));

        Assert.Equal("LoginFailed", redirect.ActionName);
        authentication.VerifyAll();
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("valid-sha1")]
    [InlineData("wrong-signature-sha1")]
    [InlineData("wrong-signature")]
    [InlineData("wrong-audience")]
    [InlineData("expired")]
    [InlineData("missing-correlation")]
    public async Task RealHttpsSamlFlowValidatesSignedResponseIssuesCookieAndLogsOut(string scenario)
    {
        var directory = Path.Combine(Path.GetTempPath(), "gias-auth-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        using var rsa = RSA.Create(2048);
        var certificateRequest = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        certificateRequest.CertificateExtensions.Add(names.Build());
        using var generatedCertificate = certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
        using var certificate = X509CertificateLoader.LoadPkcs12(generatedCertificate.Export(X509ContentType.Pfx), null, X509KeyStorageFlags.Exportable);
        var metadataRoot = new Uri(directory + Path.DirectorySeparatorChar).AbsoluteUri.TrimEnd('/');
        var issuer = metadataRoot + "/Metadata";
        XNamespace metadata = "urn:oasis:names:tc:SAML:2.0:metadata";
        XNamespace signature = "http://www.w3.org/2000/09/xmldsig#";
        var entity = new XElement(metadata + "EntityDescriptor", new XAttribute("entityID", issuer),
            new XElement(metadata + "IDPSSODescriptor", new XAttribute("protocolSupportEnumeration", "urn:oasis:names:tc:SAML:2.0:protocol"),
                new XElement(metadata + "KeyDescriptor", new XAttribute("use", "signing"), new XElement(signature + "KeyInfo",
                    new XElement(signature + "X509Data", new XElement(signature + "X509Certificate", Convert.ToBase64String(certificate.RawData))))),
                new XElement(metadata + "SingleSignOnService", new XAttribute("Binding", "urn:oasis:names:tc:SAML:2.0:bindings:HTTP-Redirect"),
                    new XAttribute("Location", "http://localhost/local-signin"))));
        entity.Save(Path.Combine(directory, "Metadata"));
        new XElement(metadata + "EntitiesDescriptor", entity).Save(Path.Combine(directory, "Federation"));
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development", ApplicationName = typeof(AccountController).Assembly.FullName });
            builder.Configuration.Sources.Clear();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
            var values = Settings("Simulator");
            values["SASimulatorUri"] = metadataRoot;
            values["PublicOrigin"] = "";
            builder.Services.AddWebUiAuthentication(Configuration(values), TimeSpan.FromMinutes(59));
            builder.Services.AddAuthorization();
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AccountController).Assembly);
            var security = new Mock<ISecurityService>(MockBehavior.Strict);
            security.Setup(x => x.GetRolesAsync(It.Is<IPrincipal>(p => p.GetUserId() == "backend-user"))).ReturnsAsync(new[] { "verified-role" });
            var preferences = new Mock<IUserPreferenceRepository>(MockBehavior.Strict);
            preferences.Setup(x => x.GetAsync("backend-user")).ReturnsAsync((UserPreference)null);
            builder.Services.AddSingleton(security.Object);
            builder.Services.AddSingleton(preferences.Object);
            builder.Services.AddSingleton(Mock.Of<ITokenRepository>());
            await using var app = builder.Build();
            app.UseMiddleware<CoreSamlFailureMiddleware>();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            app.MapGet("/auth-test/principal", (HttpContext http) => Results.Json(new { id = http.User.GetUserId(), role = http.User.IsInRole("verified-role") })).RequireAuthorization();
            await app.StartAsync();
            var samlOptions = app.Services.GetRequiredService<IOptionsMonitor<Saml2Options>>().Get("Saml2");
            Assert.Equal("http://www.w3.org/2000/09/xmldsig#rsa-sha1", samlOptions.SPOptions.MinIncomingSigningAlgorithm);
            Assert.Equal("http://www.w3.org/2001/04/xmldsig-more#rsa-sha256", samlOptions.SPOptions.OutboundSigningAlgorithm);
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Single();
            using var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CookieContainer = new CookieContainer(),
                ServerCertificateCustomValidationCallback = (request, presented, _, _) => request.RequestUri.IsLoopback && presented?.Thumbprint == certificate.Thumbprint
            };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(address) };
            using var login = await client.GetAsync("/Account/Login");
            Assert.Equal(HttpStatusCode.SeeOther, login.StatusCode);
            Assert.StartsWith("http://localhost/local-signin?", login.Headers.Location.AbsoluteUri);
            Assert.Contains(login.Headers.GetValues("Set-Cookie"), x => x.Contains("SameSite=None", StringComparison.OrdinalIgnoreCase) && x.Contains("secure", StringComparison.OrdinalIgnoreCase));
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(login.Headers.Location.Query);
            using var compressed = new MemoryStream(Convert.FromBase64String(query["SAMLRequest"].ToString()));
            using var inflated = new DeflateStream(compressed, CompressionMode.Decompress);
            using var reader = XmlReader.Create(inflated, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var requestXml = XElement.Load(reader);
            XNamespace assertion = "urn:oasis:names:tc:SAML:2.0:assertion";
            Assert.Equal("http://edubase.gov", requestXml.Element(assertion + "Issuer").Value);
            var acs = new Uri(address + "/Saml2/Acs");
            Assert.Equal(acs.AbsoluteUri, (string)requestXml.Attribute("AssertionConsumerServiceURL"));
            var response = new Saml2Response(new EntityId(issuer), certificate, acs,
                new Microsoft.IdentityModel.Tokens.Saml2.Saml2Id((string)requestXml.Attribute("ID")), null,
                new Uri("http://edubase.gov"), new[] { new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, "saml-name-id"),
                    new Claim("http://www.edubase.gov.uk/SAUserId", "backend-user")
                }, "Saml2") });
            var document = new XmlDocument { PreserveWhitespace = true };
            document.LoadXml(response.ToXml());
            document.GetElementsByTagName("Audience", assertion.NamespaceName)[0].InnerText = scenario == "wrong-audience" ? "http://other.invalid" : "http://edubase.gov";
            if (scenario == "expired")
            {
                foreach (XmlElement condition in document.GetElementsByTagName("Conditions", assertion.NamespaceName))
                {
                    condition.SetAttribute("NotBefore", DateTime.UtcNow.AddHours(-2).ToString("o"));
                    condition.SetAttribute("NotOnOrAfter", DateTime.UtcNow.AddHours(-1).ToString("o"));
                }
            }
            document.Sign(certificate, true, scenario.EndsWith("sha1", StringComparison.Ordinal)
                ? "http://www.w3.org/2000/09/xmldsig#rsa-sha1"
                : "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256");
            if (scenario == "wrong-signature" || scenario == "wrong-signature-sha1") document.GetElementsByTagName("Audience", assertion.NamespaceName)[0].InnerText = "http://tampered.invalid";
            if (scenario == "missing-correlation")
            {
                foreach (Cookie cookie in handler.CookieContainer.GetCookies(client.BaseAddress)) cookie.Expired = true;
            }
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["SAMLResponse"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(document.OuterXml)),
                ["RelayState"] = query["RelayState"].ToString()
            });
            using var accepted = await client.PostAsync(acs, form);
            if (scenario != "valid" && scenario != "valid-sha1")
            {
                Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
                Assert.Equal("/Unauthorized/LoginFailed", accepted.Headers.Location.OriginalString);
                Assert.DoesNotContain(handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>(), x => x.Name == ".AspNet.ApplicationCookie" || x.Name == ".AspNet.ExternalCookie");
                security.Verify(x => x.GetRolesAsync(It.IsAny<IPrincipal>()), Times.Never);
                return;
            }
            Assert.Equal(HttpStatusCode.SeeOther, accepted.StatusCode);
            var callbackUri = new Uri(client.BaseAddress, accepted.Headers.Location);
            Assert.Equal("/Account/ExternalLoginCallback", callbackUri.AbsolutePath);
            Assert.Equal(client.BaseAddress.GetLeftPart(UriPartial.Authority), callbackUri.GetLeftPart(UriPartial.Authority));
            Assert.Contains(handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>(), x => x.Name == ".AspNet.ExternalCookie");
            using var callback = await client.GetAsync(new Uri(client.BaseAddress, callbackUri.PathAndQuery));
            Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
            Assert.Contains(callback.Headers.GetValues("Set-Cookie"), x => x.StartsWith(".AspNet.ApplicationCookie="));
            Assert.DoesNotContain(handler.CookieContainer.GetCookies(client.BaseAddress).Cast<Cookie>(), x => x.Name == ".AspNet.ExternalCookie");
            using var principalResponse = await client.GetAsync("/auth-test/principal");
            principalResponse.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await principalResponse.Content.ReadAsStringAsync());
            Assert.Equal("backend-user", json.RootElement.GetProperty("id").GetString());
            Assert.True(json.RootElement.GetProperty("role").GetBoolean());
            using var replay = await client.PostAsync(acs, form);
            Assert.Equal("/Unauthorized/LoginFailed", replay.Headers.Location.OriginalString);
            using var logout = await client.GetAsync("/Account/LogOff");
            Assert.Equal("/", logout.Headers.Location.OriginalString);
            using var protectedResponse = await client.GetAsync("/auth-test/principal");
            Assert.Equal(HttpStatusCode.Redirect, protectedResponse.StatusCode);
            Assert.StartsWith("/Account/Login", protectedResponse.Headers.Location.AbsolutePath);
            security.VerifyAll();
            preferences.VerifyAll();
            await app.StopAsync();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Dictionary<string, string> Settings(string mode) => new()
    {
        ["AuthenticationMode"] = mode,
        ["ApplicationIdpEntityId"] = mode == "Simulator" ? "" : "https://site.invalid/saml",
        ["ExternalAuthDefaultCallbackUrl"] = "https://site.invalid/Account/ExternalLoginCallback",
        ["MetadataLocation"] = "https://idp.invalid/Metadata",
        ["PublicOrigin"] = "https://site.invalid"
    };

    private static IConfiguration Configuration(Dictionary<string, string> values) => new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
