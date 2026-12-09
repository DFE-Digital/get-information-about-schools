using Edubase.AcceptanceTests.Configuration;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.Repositories;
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
            services.AddGiasFrontEnd();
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

        private static void AddGiasFrontEnd(this ServiceCollection services)
        {
            services.AddScoped<IGiasFrontEnd, GiasFrontEndViaTheBrowser>();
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
    }
}
