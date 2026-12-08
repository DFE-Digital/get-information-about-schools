using System.Text;
using System.Xml.Linq;
using Edubase.Common.Config;
using Edubase.Data.Entity;
using Edubase.Data.Repositories;
using Edubase.Services.ExternalLookup;
using Edubase.Services.IntegrationEndPoints.AzureMaps;
using Edubase.Services.IntegrationEndPoints.CompaniesHouse;
using Edubase.Services.IntegrationEndPoints.OSPlaces;
using Edubase.Web.UI.App_Start;
using Edubase.Web.UI.Controllers;
using Edubase.Web.UI.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.App_Start
{
    public class CoreIntegrationConfigurationTests
    {
        [Theory]
        [InlineData(nameof(IFBService), "FinancialBenchmarkingUsername", "FinancialBenchmarkingPassword", "")]
        [InlineData(nameof(IFBService), "FinancialBenchmarkingUsername", "FinancialBenchmarkingPassword", "unused-password")]
        [InlineData(nameof(IFSCPDService), "FscpdUsername", "FscpdPassword", "")]
        [InlineData(nameof(IFSCPDService), "FscpdUsername", "FscpdPassword", "unused-password")]
        public async Task ThirdPartyRequestsDoNotUseRetiredBasicAuthSettings(string clientName, string usernameKey, string passwordKey, string password)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
            {
                ["FinancialBenchmarkingApiURL"] = "https://benchmark.invalid/",
                ["FscpdURL"] = "https://fscpd.invalid/",
                ["FscpdClient_Timeout"] = "2",
                [usernameKey] = "unused-user",
                [passwordKey] = password
            }).Build();
            var services = new ServiceCollection();
            services.AddWebUiIntegrationServices(configuration);
            services.AddHttpClient(clientName).ConfigurePrimaryHttpMessageHandler(() => new UnauthenticatedRequestHandler());
            using var provider = services.BuildServiceProvider();
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);
            if (clientName == nameof(IFBService))
            {
                var userAgent = Assert.Single(client.DefaultRequestHeaders.UserAgent);
                Assert.Equal("GIAS", userAgent.Product.Name);
                Assert.Equal(typeof(CoreIntegrationServiceRegistration).Assembly.GetName().Version.ToString(), userAgent.Product.Version);
            }
            using var response = await client.GetAsync("test");

            Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
            Assert.Null(client.DefaultRequestHeaders.Authorization);
        }

        [Fact]
        public void JsonTemplateOmitsRetiredThirdPartyCredentialsAndOfstedServiceSettings()
        {
            var configuration = new ConfigurationBuilder().SetBasePath(FindWebUiRoot()).AddJsonFile("appsettings.json").Build();

            foreach (var key in new[] { "FinancialBenchmarkingUsername", "FinancialBenchmarkingPassword", "FscpdUsername", "FscpdPassword",
                "OfstedService_BaseAddress", "OfstedService_Username", "OfstedService_Password", "OfstedService_CacheHours",
                "OfstedService_TimeoutSeconds", "OfstedService_RetryIntervals" })
            {
                Assert.Null(configuration[key]);
            }
            Assert.NotNull(configuration["TexunaApiUsername"]);
            Assert.NotNull(configuration["TexunaApiPassword"]);
            Assert.False(configuration.GetSection("api").Exists());
            Assert.False(configuration.GetValue<bool>("Feature_Ofsted_ShowRatings"));
            Assert.False(configuration.GetValue<bool>("Feature_Ofsted_ShowBulkUpdateGuidance"));
        }

        [Theory]
        [InlineData("GovernorSearchClient_Timeout", "45")]
        [InlineData("FBService_Timeout", "2")]
        [InlineData("FBService_RetryIntervals", "1")]
        [InlineData("FscpdClient_Timeout", "2")]
        [InlineData("FscpdClient_RetryIntervals", "1")]
        [InlineData("AzureMapService_Timeout", "2")]
        [InlineData("AzureMapService_RetryIntervals", "1,2,2,4")]
        [InlineData("OSPlacesApiServices_RetryIntervals", "1,2,2,4")]
        [InlineData("SessionExpireTimeSpan", "00:59:00")]
        [InlineData("gias.iebt.sen", "True")]
        [InlineData("gias.iebt.status", "False")]
        [InlineData("gias.iebt.suspended", "True")]
        public void JsonDefaultsPreserveConfiguredFrameworkValues(string key, string expected)
        {
            var configuration = new ConfigurationBuilder().SetBasePath(FindWebUiRoot()).AddJsonFile("appsettings.json").Build();

            Assert.Equal(expected, configuration[key]);
        }

        [Fact]
        public void JsonContentSecurityPolicyPreservesConfiguredFrameworkValue()
        {
            var configuration = new ConfigurationBuilder().SetBasePath(FindWebUiRoot()).AddJsonFile("appsettings.json").Build();
            const string expected = "base-uri 'self'; object-src 'none'; default-src 'self'; frame-ancestors 'none'; connect-src 'self' https://*.google-analytics.com https://*.analytics.google.com https://www.find-school-performance-data.service.gov.uk/ https://*.clarity.ms https://*.googletagmanager.com; frame-src https://*.googletagmanager.com; img-src 'self' data: https://*.google-analytics.com https://*.analytics.google.com https://atlas.microsoft.com https://*.clarity.ms https://*.googletagmanager.com https://fonts.gstatic.com; style-src 'self' 'unsafe-inline'; font-src 'self' data: https://fonts.gstatic.com; script-src 'self' 'nonce-inject' 'unsafe-eval' https://*.googletagmanager.com https://*.google-analytics.com https://*.analytics.google.com https://code.jquery.com https://d3js.org https://*.clarity.ms;";

            Assert.Equal(expected, configuration["Content-Security-Policy"]);
        }

        [Fact]
        public void JsonTemplatesAccountForEveryLegacySettingWithoutCopyingCredentials()
        {
            var root = FindWebUiRoot();
            var configuration = new ConfigurationBuilder().SetBasePath(root).AddJsonFile("appsettings.json").Build();
            var legacy = XDocument.Load(Path.Combine(root, "Web.config"));
            var retired = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "webpages:Version", "webpages:Enabled", "RouteDebugger:Enabled",
                "ClientValidationEnabled", "UnobtrusiveJavaScriptEnabled", "GoogleApiKeyClientSide",
                "owin:appStartup",
                "EnableApiLogging", "ApiTraceSessionRetentionCount", "api:Username", "api:Password",
                "FinancialBenchmarkingUsername", "FinancialBenchmarkingPassword", "FscpdUsername", "FscpdPassword",
                "OfstedService_BaseAddress", "OfstedService_CacheHours", "OfstedService_TimeoutSeconds",
                "OfstedService_RetryIntervals", "OfstedService_Username", "OfstedService_Password"
            };

            foreach (var setting in legacy.Root.Element("appSettings").Elements("add"))
            {
                var name = setting.Attribute("key").Value;
                Assert.True(configuration[name] != null || retired.Contains(name), "Unaccounted legacy setting: " + name);
            }
            foreach (var connection in legacy.Root.Element("connectionStrings").Elements("add"))
            {
                Assert.Equal(string.Empty, configuration.GetConnectionString(connection.Attribute("name").Value));
            }
            foreach (var setting in configuration.AsEnumerable().Where(x => x.Value != null))
            {
                if (setting.Key.EndsWith("Password", StringComparison.OrdinalIgnoreCase)
                    || setting.Key.EndsWith("Username", StringComparison.OrdinalIgnoreCase)
                    || setting.Key.EndsWith("ApiKey", StringComparison.OrdinalIgnoreCase)
                    || setting.Key.EndsWith("BaseAddress", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Equal(string.Empty, setting.Value);
                }
            }

            Assert.Equal("localdev", configuration["Environment"]);
            Assert.Equal("Disabled", configuration["AuthenticationMode"]);
            Assert.Null(configuration["ExternalAuthenticationScheme"]);
            foreach (var key in new[] { "ApplicationIdpEntityId", "ExternalAuthDefaultCallbackUrl", "MetadataLocation", "PublicOrigin", "SASimulatorUri", "SASimulatorGuid" })
            {
                Assert.Equal(string.Empty, configuration[key]);
            }
            Assert.Equal("72", configuration["FinancialBenchmarkingCacheHours"]);
            Assert.False(configuration.GetValue<bool>("Feature_Ofsted_ShowRatings"));
            Assert.False(configuration.GetValue<bool>("Feature_Ofsted_ShowBulkUpdateGuidance"));
            foreach (var key in new[] { "HttpClient_Timeout", "LookupClient_Timeout", "GovernorSearchClient_Timeout",
                "AzureMapsUrl", "xSourceIpOverride", "gias.iebt.sen", "gias.iebt.status", "gias.iebt.suspended", "Logging:LogLevel:Default" })
            {
                Assert.NotNull(configuration[key]);
            }
        }

        [Theory]
        [InlineData("Texuna", "TexunaApiBaseAddress", "TexunaApiUsername", "TexunaApiPassword")]
        [InlineData("Lookup", "LookupApiBaseAddress", "LookupApiUsername", "LookupApiPassword")]
        [InlineData("GovernorSearch", "GovernorSearchApiBaseAddress", "GovernorSearchApiUsername", "GovernorSearchApiPassword")]
        public void BackendClientsUseLayeredHostSettings(string clientName, string addressKey, string usernameKey, string passwordKey)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["HttpClient_Timeout"] = "30",
                    [addressKey] = "https://base.invalid/api/",
                    [usernameKey] = "base-user",
                    [passwordKey] = "base-test-password"
                })
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    [addressKey] = "https://development.invalid/backend/",
                    [usernameKey] = "override-user",
                    [passwordKey] = "override-test-password"
                }).Build();
            using var provider = CreateProvider(configuration);
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

            Assert.Equal(new Uri("https://development.invalid/backend/"), client.BaseAddress);
            Assert.Equal("Basic", client.DefaultRequestHeaders.Authorization.Scheme);
            Assert.Equal("override-user:override-test-password",
                Encoding.ASCII.GetString(Convert.FromBase64String(client.DefaultRequestHeaders.Authorization.Parameter)));
            var adapter = provider.GetRequiredService<IApplicationConfiguration>();
            Assert.Equal(configuration[addressKey], adapter.Get(addressKey));
            configuration[addressKey] = "https://updated.invalid/api/";
            Assert.Equal("https://updated.invalid/api/", adapter.Get(addressKey));
        }

        [Theory]
        [InlineData("")]
        [InlineData("relative/path")]
        [InlineData("file:///local/path")]
        [InlineData("https://user:test-secret@backend.invalid/")]
        public void InvalidBackendAddressesFailExplicitlyWithoutLeakingTheirValues(string value)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
            {
                ["TexunaApiBaseAddress"] = value
            }).Build();
            using var provider = CreateProvider(configuration);

            var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IHttpClientFactory>().CreateClient("Texuna"));

            Assert.Contains("TexunaApiBaseAddress", exception.Message);
            Assert.DoesNotContain("test-secret", exception.Message);
        }

        [Fact]
        public void PartialBackendCredentialsFailExplicitly()
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
            {
                ["LookupApiBaseAddress"] = "https://lookup.invalid/",
                ["LookupApiPassword"] = "test-password-not-a-credential"
            }).Build();
            using var provider = CreateProvider(configuration);

            var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IHttpClientFactory>().CreateClient("Lookup"));

            Assert.Contains("LookupApiUsername", exception.Message);
            Assert.Contains("LookupApiPassword", exception.Message);
            Assert.DoesNotContain("test-password-not-a-credential", exception.Message);
        }

        [Fact]
        public void ThirdPartyServicesResolveAndGenerateConfiguredPublicUrlsWithoutNetworkAccess()
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
            {
                ["FinancialBenchmarkingURL"] = "https://benchmark-public.invalid/",
                ["FinancialBenchmarkingApiURL"] = "https://benchmark-api.invalid/",
                ["FscpdURL"] = "https://fscpd.invalid/",
                ["FscpdClient_Timeout"] = "10",
                ["OSPlacesUrl"] = "https://places.invalid/",
                ["AzureMapsBaseAddress"] = "https://maps.invalid/"
            }).Build();
            using var provider = CreateProvider(configuration);

            Assert.Equal("https://benchmark-public.invalid/school/detail?urn=123", provider.GetRequiredService<IFBService>().PublicURL(123, FbType.School));
            Assert.Equal("https://benchmark-api.invalid/api/schoolstatus/123", Assert.IsType<FBService>(provider.GetRequiredService<IFBService>()).ApiUrl(123, FbType.School));
            Assert.StartsWith("https://fscpd.invalid/school/123/", provider.GetRequiredService<IFSCPDService>().PublicURL(123, "Test school"));
            Assert.IsType<AzureMapsService>(provider.GetRequiredService<IAzureMapsService>());
            Assert.IsType<OSPlacesApiService>(provider.GetRequiredService<IOSPlacesApiService>());
            Assert.IsType<CompaniesHouseService>(provider.GetRequiredService<ICompaniesHouseService>());
            Assert.IsType<ExternalLookupService>(provider.GetRequiredService<IExternalLookupService>());
        }

        [Fact]
        public void HostConfigurationAdapterReadsConnectionStringsFromTheCorrectSection()
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
            {
                ["FrontEndDatabase"] = "legacy-test-value",
                ["ConnectionStrings:FrontEndDatabase"] = "section-test-value"
            }).Build();

            var adapter = new HostApplicationConfiguration(configuration);

            Assert.Equal("section-test-value", adapter.GetConnectionString("FrontEndDatabase"));
            Assert.Equal("legacy-test-value", adapter.Get("FrontEndDatabase"));
        }

        [Theory]
        [InlineData(null, "", "localhost")]
        [InlineData("approved.invalid", " other.invalid, approved.invalid ", "approved.invalid")]
        [InlineData("untrusted.invalid", "approved.invalid", null)]
        [InlineData("untrusted.invalid", "", null)]
        public void ForwardedHostsUseTheHostConfigurationAllowlist(string forwardedHost, string allowlist, string expectedHost)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
            {
                ["AllowedForwardedHostNames"] = allowlist
            }).Build();
            using var provider = new ServiceCollection().AddSingleton<IConfiguration>(configuration).BuildServiceProvider();
            var http = new DefaultHttpContext { RequestServices = provider };
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("localhost", 57188);
            http.Request.Path = "/about";
            if (forwardedHost != null)
            {
                http.Request.Headers["X-Forwarded-Host"] = forwardedHost;
            }
            var helper = new Mock<IUrlHelper>();
            helper.SetupGet(x => x.ActionContext).Returns(new ActionContext(http, new RouteData(), new ActionDescriptor()));

            if (expectedHost == null)
            {
                Assert.Throws<Edubase.Web.UI.Exceptions.InvalidForwardedHostException>(() =>
                    Edubase.Web.UI.Helpers.UrlHelperExtensions.GetForwardedHeaderAwareUrl(helper.Object));
            }
            else
            {
                var result = Edubase.Web.UI.Helpers.UrlHelperExtensions.GetForwardedHeaderAwareUrl(helper.Object);
                Assert.Equal(expectedHost, result.Host);
                Assert.Equal("https", result.Scheme);
                Assert.Equal("/about", result.AbsolutePath);
            }
        }

        [Fact]
        public async Task HomepageRendersThirdPartyLinksAndNamesFromHostConfiguration()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(HomeController).Assembly.FullName,
                ContentRootPath = FindWebUiRoot(),
                WebRootPath = "public",
                EnvironmentName = "Development"
            });
            builder.Logging.ClearProviders();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string>
            {
                ["FscpdHomeUrl"] = "https://fscpd-public.invalid/",
                ["FscpdServiceName"] = "Configured spending service",
                ["FinancialBenchmarkingURL"] = "https://benchmark-public.invalid/"
            });
            builder.Services.AddControllersWithViews();
            var banners = new Mock<INotificationBannerRepository>(MockBehavior.Strict);
            banners.Setup(x => x.GetNotificationBanners(2)).Returns(Array.Empty<NotificationBanner>());
            builder.Services.AddSingleton(banners.Object);
            await using var app = builder.Build();
            app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
            using var scope = app.Services.CreateScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("localhost", 57188);
            http.Request.Path = "/";
            http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(), "render-test"));
            var routes = new RouteData();
            routes.Values["controller"] = "Home";
            routes.Values["action"] = "Index";
            var action = new ActionContext(http, routes, new ActionDescriptor());
            var view = scope.ServiceProvider.GetRequiredService<ICompositeViewEngine>()
                .GetView(null, "~/Views/Home/Index.cshtml", isMainPage: true);
            Assert.True(view.Success);
            using var writer = new StringWriter();
            var data = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
            {
                Model = new HomepageViewModel(Array.Empty<NewsArticle>())
            };
            await view.View.RenderAsync(new ViewContext(action, view.View, data,
                new TempDataDictionary(http, scope.ServiceProvider.GetRequiredService<ITempDataProvider>()), writer, new HtmlHelperOptions()));

            var html = writer.ToString();
            Assert.Contains("Configured spending service", html);
            Assert.Contains("href=\"https://fscpd-public.invalid/?utm_source=gias&amp;utm_medium=referral&amp;utm_campaign=homepage\"", html);
            Assert.Contains("href=\"https://benchmark-public.invalid/?utm_source=gias&amp;utm_medium=referral&amp;utm_campaign=homepage\"", html);
        }

        private static ServiceProvider CreateProvider(IConfiguration configuration)
        {
            var services = new ServiceCollection();
            services.AddWebUiIntegrationServices(configuration);
            return services.BuildServiceProvider();
        }

        private sealed class UnauthenticatedRequestHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Assert.Null(request.Headers.Authorization);
                Assert.Equal("/test", request.RequestUri.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NoContent));
            }
        }

        private static string FindWebUiRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "Edubase.Web.UI");
                if (File.Exists(Path.Combine(candidate, "Edubase.Web.UI.csproj")))
                {
                    return candidate;
                }
            }
            throw new DirectoryNotFoundException("Cannot locate the Web.UI configuration templates.");
        }
    }
}
