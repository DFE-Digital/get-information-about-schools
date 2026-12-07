using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using Edubase.Common.Cache;
using Edubase.Services;
using Edubase.Services.Core;
using Edubase.Services.Enums;
using Edubase.Services.Establishments;
using Edubase.Services.Governors;
using Edubase.Services.Governors.Search;
using Edubase.Services.Lookup;
using Edubase.Services.ExternalLookup;
using Edubase.Services.IntegrationEndPoints.AzureMaps;
using Edubase.Services.IntegrationEndPoints.OSPlaces;
using Edubase.Web.UI.App_Start;
using Edubase.Web.UI.Controllers;
using Edubase.Web.UI.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.App_Start
{
    public class CoreBackendWiringTests
    {
        [Fact]
        public void BackendTimeoutsAreIndependentAndUseHostOverrides()
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(Settings())
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["HttpClient_Timeout"] = "17",
                    ["LookupClient_Timeout"] = "23",
                    ["GovernorSearchClient_Timeout"] = "45"
                }).Build();
            using var provider = IntegrationProvider(configuration);
            var factory = provider.GetRequiredService<IHttpClientFactory>();

            using var main = factory.CreateClient("Texuna");
            using var lookup = factory.CreateClient("Lookup");
            using var governors = factory.CreateClient("GovernorSearch");

            Assert.Equal(TimeSpan.FromSeconds(17), main.Timeout);
            Assert.Equal(TimeSpan.FromSeconds(23), lookup.Timeout);
            Assert.Equal(TimeSpan.FromSeconds(45), governors.Timeout);
        }

        [Theory]
        [InlineData("Lookup", "LookupClient_Timeout", null, 10)]
        [InlineData("Lookup", "LookupClient_Timeout", "invalid", 10)]
        [InlineData("GovernorSearch", "GovernorSearchClient_Timeout", null, 30)]
        [InlineData("GovernorSearch", "GovernorSearchClient_Timeout", "invalid", 30)]
        public void OptionalBackendTimeoutsPreserveLegacyParseFallbacks(string name, string key, string value, int seconds)
        {
            var settings = Settings();
            settings[key] = value;
            using var provider = IntegrationProvider(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(name);
            Assert.Equal(TimeSpan.FromSeconds(seconds), client.Timeout);
        }

        [Theory]
        [InlineData("Texuna", "HttpClient_Timeout", null)]
        [InlineData("Texuna", "HttpClient_Timeout", "invalid")]
        [InlineData("Texuna", "HttpClient_Timeout", "0")]
        [InlineData("Lookup", "LookupClient_Timeout", "-1")]
        [InlineData("GovernorSearch", "GovernorSearchClient_Timeout", "2147483647")]
        public void MissingRequiredOrOutOfRangeTimeoutsFailWithKeyNames(string name, string key, string value)
        {
            var settings = Settings();
            settings[key] = value;
            using var provider = IntegrationProvider(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
            var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IHttpClientFactory>().CreateClient(name));
            Assert.Contains(key, exception.Message);
            Assert.DoesNotContain("main-test-password", exception.Message);
        }

        [Theory]
        [InlineData("Lookup", "LookupApiBaseAddress", "LookupApiUsername", "LookupApiPassword")]
        [InlineData("GovernorSearch", "GovernorSearchApiBaseAddress", "GovernorSearchApiUsername", "GovernorSearchApiPassword")]
        public void SpecializedClientsFallBackIndividuallyToMainSettings(string name, string addressKey, string usernameKey, string passwordKey)
        {
            var settings = Settings();
            settings[addressKey] = " ";
            settings[usernameKey] = "special-test-user";
            settings[passwordKey] = "";
            using var provider = IntegrationProvider(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(name);

            Assert.Equal(new Uri("https://main.invalid/api/"), client.BaseAddress);
            Assert.Equal("special-test-user:main-test-password", DecodeCredentials(client));
        }

        [Fact]
        public void MainBackendUsesOnlyTexunaCredentialsAndIgnoresLegacyOverrides()
        {
            var settings = Settings();
            settings["api:Username"] = "obsolete-test-user";
            settings["api:Password"] = "obsolete-test-password";
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            using var provider = IntegrationProvider(configuration);
            var factory = provider.GetRequiredService<IHttpClientFactory>();
            using var client = factory.CreateClient("Texuna");
            Assert.Equal("main-test-user:main-test-password", DecodeCredentials(client));

            configuration["TexunaApiUsername"] = "";
            configuration["TexunaApiPassword"] = "";
            using var unauthenticatedClient = factory.CreateClient("Texuna");
            Assert.Null(unauthenticatedClient.DefaultRequestHeaders.Authorization);
        }

        [Fact]
        public async Task ControllersOutsideAuthAndLegacyAdminSurfacesActivateWithoutConnectingToDependencies()
        {
            await using var app = CreateApplication();
            using var scope = app.Services.CreateScope();
            var types = typeof(HomeController).Assembly.GetTypes()
                .Where(type => !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type)
                    && type != typeof(AccountController) && type != typeof(AdminController)).ToArray();
            Assert.Contains(types, type => type.Name == "EstablishmentController");
            Assert.Contains(types, type => type.Name == "GroupController");
            Assert.Contains(types, type => type.Name == "GovernorController");
            foreach (var type in types)
            {
                var controller = ActivatorUtilities.CreateInstance(scope.ServiceProvider, type);
                Assert.Equal(type, controller.GetType());
                (controller as IDisposable)?.Dispose();
            }
        }

        [Fact]
        public async Task BackendDomainServicesRouteToTheirSeparateClientsAndShareScopedLookupBindings()
        {
            var requests = new List<(string Name, Uri Address, string Credentials)>();
            await using var app = CreateApplication(services =>
            {
                foreach (var name in new[] { "Texuna", "Lookup", "GovernorSearch" })
                {
                    services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new RecordingHandler(name, requests));
                }
            });
            using var scope = app.Services.CreateScope();
            var services = scope.ServiceProvider;
            var context = new DefaultHttpContext { RequestServices = services };
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
            var user = new ClaimsPrincipal(new ClaimsIdentity());

            var establishment = await services.GetRequiredService<IEstablishmentReadService>().GetAsync(123456, user);
            var lookups = await services.GetRequiredService<ILookupService>().LocalAuthorityGetAllAsync();
            var governors = await services.GetRequiredService<IGovernorsReadService>().SearchAsync(new GovernorSearchPayload { GovernorTypesFlags = Array.Empty<eGovernorTypesFlag>() }, user);

            Assert.Equal(123456, establishment.GetResult().Urn);
            Assert.Equal("Test LA", Assert.Single(lookups).Name);
            Assert.Equal(0, governors.Count);
            Assert.Collection(requests,
                request => { Assert.Equal("Texuna", request.Name); Assert.Equal("https://main.invalid/api/establishment/123456", request.Address.AbsoluteUri); Assert.Equal("main-test-user:main-test-password", request.Credentials); },
                request => { Assert.Equal("Lookup", request.Name); Assert.Equal("https://lookup.invalid/api/lookup/local-authorities", request.Address.AbsoluteUri); Assert.Equal("lookup-test-user:lookup-test-password", request.Credentials); },
                request => { Assert.Equal("GovernorSearch", request.Name); Assert.Equal("https://governors.invalid/api/governor/search", request.Address.AbsoluteUri); Assert.Equal("governor-test-user:governor-test-password", request.Credentials); });
            Assert.Same(services.GetRequiredService<ILookupService>(), services.GetRequiredService<IUserDependentLookupService>());
            Assert.Same(services.GetRequiredService<Edubase.Services.HttpClientWrapper>(), services.GetRequiredService<IHttpClientWrapper>());
            using var otherScope = app.Services.CreateScope();
            Assert.NotSame(services.GetRequiredService<IClientStorage>(), otherScope.ServiceProvider.GetRequiredService<IClientStorage>());
        }

        [Fact]
        public async Task HostConfiguredLocalCacheWorksAndHostedCacheRequiresRedisExplicitly()
        {
            await using var app = CreateApplication();
            var config = app.Services.GetRequiredService<CacheConfig>();
            Assert.False(config.IsCentralCacheEnabled);
            Assert.StartsWith("localdev_", config.CacheDomain);
            var cache = app.Services.GetRequiredService<ICacheAccessor>();
            await cache.SetAsync("backend-wiring-test", new[] { "original" });
            var first = await cache.GetAsync<string[]>("backend-wiring-test");
            Assert.Equal("original", Assert.Single(first));
            Assert.Same(first, await cache.GetAsync<string[]>("backend-wiring-test"));

            await using var hosted = CreateApplication(settings: new Dictionary<string, string> { ["Environment"] = "testhosted" });
            var exception = Assert.Throws<InvalidOperationException>(() => hosted.Services.GetRequiredService<ICacheAccessor>());
            Assert.Contains("ConnectionStrings:Redis", exception.Message);
        }

        [Theory]
        [InlineData(typeof(IFBService), "FBService_Timeout")]
        [InlineData(typeof(IFSCPDService), "FscpdClient_Timeout")]
        [InlineData(typeof(IAzureMapsService), "AzureMapService_Timeout")]
        [InlineData(typeof(IOSPlacesApiService), "OSPlacesApiServices_Timeout")]
        public void ThirdPartyHttpClientsAlsoApplyTheirConfiguredTimeouts(Type clientType, string key)
        {
            var settings = Settings();
            settings[key] = "2";
            using var provider = IntegrationProvider(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientType.Name);
            Assert.Equal(TimeSpan.FromSeconds(2), client.Timeout);
        }

        [Fact]
        public void AzureMapsUsesOriginalUrlKeyAndSupportsTheEarlierMigrationAlias()
        {
            var settings = Settings();
            settings["AzureMapsBaseAddress"] = "https://alias-maps.invalid/";
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            using var provider = IntegrationProvider(configuration);
            var factory = provider.GetRequiredService<IHttpClientFactory>();
            using var original = factory.CreateClient(nameof(IAzureMapsService));
            Assert.Equal(new Uri("https://maps.invalid/"), original.BaseAddress);
            configuration["AzureMapsUrl"] = "";
            using var alias = factory.CreateClient(nameof(IAzureMapsService));
            Assert.Equal(new Uri("https://alias-maps.invalid/"), alias.BaseAddress);
        }

        [Theory]
        [InlineData("gias.iebt.sen", true)]
        [InlineData("gias.iebt.status", false)]
        [InlineData("gias.iebt.suspended", true)]
        public void RazorFeatureFlagsReadTheHostConfiguration(string key, bool enabled)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { [key] = enabled.ToString() }).Build();
            using var provider = new ServiceCollection().AddSingleton<IConfiguration>(configuration).BuildServiceProvider();
            var html = new Mock<IHtmlHelper>();
            html.SetupGet(x => x.ViewContext).Returns(new ViewContext { HttpContext = new DefaultHttpContext { RequestServices = provider } });
            Assert.Equal(enabled, html.Object.FeatureEnabled(key));
            Assert.False(html.Object.FeatureEnabled("unconfigured-feature"));
        }

        private static string DecodeCredentials(HttpClient client) => Encoding.ASCII.GetString(Convert.FromBase64String(client.DefaultRequestHeaders.Authorization.Parameter));

        private static ServiceProvider IntegrationProvider(IConfiguration configuration)
        {
            var services = new ServiceCollection();
            services.AddWebUiIntegrationServices(configuration);
            return services.BuildServiceProvider();
        }

        private static WebApplication CreateApplication(Action<IServiceCollection> configure = null, Dictionary<string, string> settings = null)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(HomeController).Assembly.FullName,
                EnvironmentName = "Development"
            });
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(Settings());
            if (settings != null) builder.Configuration.AddInMemoryCollection(settings);
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddWebUiFoundationServices(builder.Configuration);
            configure?.Invoke(builder.Services);
            return builder.Build();
        }

        private static Dictionary<string, string> Settings() => new Dictionary<string, string>
        {
            ["Environment"] = "localdev",
            ["ConnectionStrings:FrontEndDatabase"] = "Server=sql.invalid;Database=TestOnly;Integrated Security=True",
            ["ConnectionStrings:DataConnectionString"] = "UseDevelopmentStorage=true",
            ["ConnectionStrings:Redis"] = "",
            ["TexunaApiBaseAddress"] = "https://main.invalid/api/",
            ["TexunaApiUsername"] = "main-test-user", ["TexunaApiPassword"] = "main-test-password", ["HttpClient_Timeout"] = "30",
            ["LookupApiBaseAddress"] = "https://lookup.invalid/api/",
            ["LookupApiUsername"] = "lookup-test-user", ["LookupApiPassword"] = "lookup-test-password", ["LookupClient_Timeout"] = "10",
            ["GovernorSearchApiBaseAddress"] = "https://governors.invalid/api/",
            ["GovernorSearchApiUsername"] = "governor-test-user", ["GovernorSearchApiPassword"] = "governor-test-password", ["GovernorSearchClient_Timeout"] = "30",
            ["FinancialBenchmarkingApiURL"] = "https://benchmark.invalid/",
            ["FscpdURL"] = "https://fscpd.invalid/", ["FscpdClient_Timeout"] = "10",
            ["AzureMapsUrl"] = "https://maps.invalid/", ["OSPlacesUrl"] = "https://places.invalid/"
        };

        private sealed class RecordingHandler : HttpMessageHandler
        {
            private readonly string _name;
            private readonly List<(string Name, Uri Address, string Credentials)> _requests;
            public RecordingHandler(string name, List<(string Name, Uri Address, string Credentials)> requests) { _name = name; _requests = requests; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                _requests.Add((_name, request.RequestUri, Encoding.ASCII.GetString(Convert.FromBase64String(request.Headers.Authorization.Parameter))));
                var json = _name == "Texuna" ? "{\"urn\":123456,\"name\":\"Test school\"}" :
                    _name == "Lookup" ? "[{\"id\":1,\"name\":\"Test LA\"}]" : "{\"count\":0,\"items\":[]}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent(json, Encoding.UTF8, "application/json") });
            }
        }
    }
}
