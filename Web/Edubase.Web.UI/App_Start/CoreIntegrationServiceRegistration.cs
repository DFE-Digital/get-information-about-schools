using System;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using Edubase.Common.Config;
using Edubase.Services.ExternalLookup;
using Edubase.Services.IntegrationEndPoints.AzureMaps;
using Edubase.Services.IntegrationEndPoints.CompaniesHouse;
using Edubase.Services.IntegrationEndPoints.OSPlaces;
using Edubase.Services.Texuna.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Edubase.Web.UI.App_Start
{
    public static class CoreIntegrationServiceRegistration
    {
        public static void AddWebUiIntegrationServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSingleton<IApplicationConfiguration>(new HostApplicationConfiguration(configuration));

            services.AddHttpClient("Texuna", client => ConfigureBackendClient(client, configuration,
                    "TexunaApiBaseAddress", "TexunaApiUsername", "TexunaApiPassword", "HttpClient_Timeout"))
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
            services.AddHttpClient("Lookup", client => ConfigureBackendClient(client, configuration,
                    "LookupApiBaseAddress", "LookupApiUsername", "LookupApiPassword", "LookupClient_Timeout", 10))
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
            services.AddHttpClient("GovernorSearch", client => ConfigureBackendClient(client, configuration,
                    "GovernorSearchApiBaseAddress", "GovernorSearchApiUsername", "GovernorSearchApiPassword", "GovernorSearchClient_Timeout", 30))
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });

            services.AddHttpClient<IFBService, FBService>(client => ConfigureClient(client, configuration,
                    "FinancialBenchmarkingApiURL", "FBService_Timeout", 10))
                .ConfigureHttpClient(client => client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(
                    "GIAS", typeof(CoreIntegrationServiceRegistration).Assembly.GetName().Version.ToString())))
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
            services.AddHttpClient<IFSCPDService, FSCPDService>(client => ConfigureClient(client, configuration,
                    "FscpdURL", "FscpdClient_Timeout"))
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
            services.AddHttpClient<IAzureMapsService, AzureMapsService>(client => ConfigureClient(client, configuration,
                "AzureMapsUrl", timeoutKey: "AzureMapService_Timeout", timeoutFallback: 10)).RemoveAllLoggers();
            services.AddHttpClient<IOSPlacesApiService, OSPlacesApiService>(client => ConfigureClient(client, configuration,
                "OSPlacesUrl", timeoutKey: "OSPlacesApiServices_Timeout", timeoutFallback: 10)).RemoveAllLoggers();
            services.AddTransient<ICompaniesHouseService, CompaniesHouseService>();
            services.AddTransient<IExternalLookupService, ExternalLookupService>();
        }

        private static void ConfigureBackendClient(HttpClient client, IConfiguration configuration,
            string addressKey, string usernameKey, string passwordKey, string timeoutKey, int? timeoutFallback = null)
        {
            var address = configuration[addressKey];
            var username = configuration[usernameKey];
            var password = configuration[passwordKey];
            var mainUsername = configuration["TexunaApiUsername"];
            var mainPassword = configuration["TexunaApiPassword"];

            if (addressKey != "TexunaApiBaseAddress" && string.IsNullOrWhiteSpace(address))
            {
                address = configuration["TexunaApiBaseAddress"];
            }

            ConfigureAddressAndCredentials(client, addressKey, address, usernameKey, passwordKey,
                FirstNonEmpty(username, mainUsername), FirstNonEmpty(password, mainPassword));
            ConfigureTimeout(client, configuration, timeoutKey, timeoutFallback);
        }

        private static string FirstNonEmpty(string value, string fallback) => string.IsNullOrEmpty(value) ? fallback : value;

        private static void ConfigureClient(HttpClient client, IConfiguration configuration,
            string addressKey, string timeoutKey, int? timeoutFallback = null)
        {
            var address = configuration[addressKey];
            if (addressKey == "AzureMapsUrl" && string.IsNullOrWhiteSpace(address))
            {
                address = configuration["AzureMapsBaseAddress"];
            }
            ConfigureAddressAndCredentials(client, addressKey, address, null, null, null, null);
            ConfigureTimeout(client, configuration, timeoutKey, timeoutFallback);
        }

        private static void ConfigureTimeout(HttpClient client, IConfiguration configuration, string key, int? fallback)
        {
            if (!int.TryParse(configuration[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
            {
                if (!fallback.HasValue)
                {
                    throw new InvalidOperationException($"Configure {key} with a positive integer timeout in seconds before using this integration.");
                }
                seconds = fallback.Value;
            }
            if (seconds <= 0 || seconds > int.MaxValue / 1000)
            {
                throw new InvalidOperationException($"Configure {key} with a positive timeout in seconds within the supported HTTP client range.");
            }
            client.Timeout = TimeSpan.FromSeconds(seconds);
        }

        private static void ConfigureAddressAndCredentials(HttpClient client, string addressKey, string addressValue,
            string usernameKey, string passwordKey, string username, string password)
        {
            if (!Uri.TryCreate(addressValue, UriKind.Absolute, out var address)
                || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp)
                || !string.IsNullOrEmpty(address.UserInfo))
            {
                throw new InvalidOperationException($"Configure {addressKey} with an absolute HTTP(S) address without embedded credentials before using this integration.");
            }

            client.BaseAddress = address;
            if (usernameKey == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(username) != string.IsNullOrEmpty(password))
            {
                throw new InvalidOperationException($"Configure both {usernameKey} and {passwordKey}, or leave both empty for an unauthenticated development endpoint.");
            }

            if (!string.IsNullOrEmpty(username))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
                    new BasicAuthCredentials(username, password).ToString());
            }
        }
    }
}
