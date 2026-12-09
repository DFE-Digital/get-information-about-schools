using System.Net;
using Edubase.AcceptanceTests.Apis;
using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.Establishments;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.Repositories;
using Edubase.AcceptanceTests.SigninAuthorities;
using Edubase.AcceptanceTests.UserPreferences;
using Edubase.AcceptanceTests.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll.Microsoft.Extensions.DependencyInjection;

namespace Edubase.AcceptanceTests.DependencyInjection
{
    internal static class DependencyInjection
    {
        [ScenarioDependencies]
        public static IServiceCollection CreateServices()
        {
            var settings = Settings.CreateFromXml("Configuration/acceptance.tests.config.alwaysignore");

            var services = new ServiceCollection();

            services.AddAcceptanceTestLogging();
            services.AddSingleton(settings);

            //services.AddHardCodedUsers();
            services.AddSqlServer(settings);
            services.AddUsersInSqlServer(settings);
            services.AddEstablishmentsFromGiasFrontEnd();
            services.AddGiasFrontEnd(settings);
            services.AddUserPreferencesInPersistentStorage(settings);

            return services;
        }

        private static void AddAcceptanceTestLogging(this ServiceCollection services)
        {
            services.AddScoped<IAcceptanceTestLogger, ReqnrollLogger>();
        }

        private static void AddHardCodedUsers(this ServiceCollection services)
        {
            services.AddScoped<IUsers>(sp => new UsersFromHardCodedValues(sp.GetRequiredService<Settings>().Environment));
        }

        private static void AddSqlServer(this ServiceCollection services, Settings settings)
        {
            services.AddDbContext<AcceptanceTestsDbContext>(options => options.UseSqlServer(settings.ConnectionStrings.AzureSqlServer));
        }

        private static void AddUsersInSqlServer(this ServiceCollection services, Settings settings)
        {
            services.AddScoped<IUsers, UsersInSqlServer>(sp =>
                new UsersInSqlServer(sp.GetRequiredService<AcceptanceTestsDbContext>(), sp.GetRequiredService<IAcceptanceTestLogger>()));
        }

        private static void AddEstablishmentsFromGiasFrontEnd(this ServiceCollection services)
        {
            services.AddScoped<IEstablishments>(sp => sp.GetRequiredService<GiasFrontEndViaTheBrowser>());
            services.AddScoped<IEstablishmentSearchResultsScreen, EstablishmentSearchResultsScreenFromGiasFrontEnd>();
        }

        private static void AddUserPreferencesInPersistentStorage(this ServiceCollection services, Settings settings)
        {
            services.AddScoped<IUserPreferencesInMigrationSource>(sp => new UserPreferencesInAzureTableStorage(settings.ConnectionStrings.AzureTableStorage));
            services.AddScoped<IUserPreferencesInMigrationTarget, UserPreferencesInSqlServer>();

            if (!settings.FeatureFlags.UserPreferencesMigrated)
            {
                services.AddScoped<IUserPreferencesInPersistentStorage>(sp =>
                    sp.GetRequiredService<IUserPreferencesInMigrationSource>());
            }
            else
            {
                services.AddScoped<IUserPreferencesInPersistentStorage>(sp =>
                    sp.GetRequiredService<IUserPreferencesInMigrationTarget>());
            }
        }

        private static void AddGiasFrontEnd(this ServiceCollection services, Settings settings)
        {
            services.AddScoped<GiasFrontEndViaTheBrowser>();

            // Factory-pooled handlers share cookies across scenario scopes.
            // Give each scenario its own handler and authenticated session.
            services.AddScoped<HttpClientHandler>(_ =>
            {
                var networkCredentials = new NetworkCredential(
                    settings.GiasFrontEnd.HttpAuthModuleUserName,
                    settings.GiasFrontEnd.HttpAuthModulePassword);

                return new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    Credentials = networkCredentials,
                    CookieContainer = new CookieContainer()
                };
            });

            services.AddScoped<HttpClient>(sp => new HttpClient(
                sp.GetRequiredService<HttpClientHandler>(), disposeHandler: false)
            {
                BaseAddress = new Uri(settings.GiasFrontEnd.BaseAddress)
            });

            var name = "HttpClientNameForAzureSignInSimulator";

            services.AddHttpClient(name)
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                {
                    AllowAutoRedirect = false
                });

            services.AddScoped<IApi>(sp =>
            {
                var factory = sp.GetRequiredService<IHttpClientFactory>();
                var simulatorClient = factory.CreateClient(name);

                return new HttpApi(simulatorClient);
            });

            services.AddScoped<ISignInAuthority>(serviceProvider =>
            {
                if (settings.UseLocalSignIn)
                {
                    return new SigninSimulatorOnLocalMachine(
                        serviceProvider.GetRequiredService<HttpClient>());
                }

                return new SigninSimulatorInAzure(
                    serviceProvider.GetRequiredService<HttpClient>(),
                    serviceProvider.GetRequiredService<IApi>(), settings.Environment);
            });

            services.AddScoped<IGiasFrontEnd>(sp =>
            {
                var feature = sp.GetRequiredService<FeatureContext>().FeatureInfo.Title;
                if (feature == "Tokens" || feature == "User Preferences" || feature == "Establishments")
                {
                    return sp.GetRequiredService<GiasFrontEndViaTheBrowser>();
                }

                var httpClient = sp.GetRequiredService<HttpClient>();
                var signInAuthority = sp.GetRequiredService<ISignInAuthority>();

                return new GiasFrontEndViaHttp(httpClient, signInAuthority);
            });
        }
    }
}
