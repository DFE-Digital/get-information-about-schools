using System;
using System.Net.Http;
using System.Net.Http.Formatting;
using Edubase.Common.Cache;
using Edubase.Common.Config;
using Edubase.Data;
using Edubase.Services;
using Edubase.Services.Approvals;
using Edubase.Services.Core;
using Edubase.Services.DataQuality;
using Edubase.Services.Downloads;
using Edubase.Services.Establishments;
using Edubase.Services.Establishments.Downloads;
using Edubase.Services.Geo;
using Edubase.Services.Governors;
using Edubase.Services.Governors.Downloads;
using Edubase.Services.Groups;
using Edubase.Services.Groups.Downloads;
using Edubase.Services.Lookup;
using Edubase.Services.Security;
using Edubase.Services.Texuna.Approvals;
using Edubase.Services.Texuna.ChangeHistory;
using Edubase.Services.Texuna.Establishments;
using Edubase.Services.Texuna.Governors;
using Edubase.Services.Texuna.Groups;
using Edubase.Services.Texuna.Lookup;
using Edubase.Services.Texuna.Security;
using Edubase.Services.Texuna.Downloads;
using Edubase.Services.Texuna.Core;
using Edubase.Web.Resources;
using Edubase.Web.UI.Areas;
using Edubase.Web.UI.Controllers.Api;
using Edubase.Web.UI.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.WindowsAzure.Storage;
using Newtonsoft.Json;

namespace Edubase.Web.UI.App_Start
{
    public static class CoreBackendServiceRegistration
    {
        public static void AddWebUiBackendServices(this IServiceCollection services)
        {
            services.AddSingleton(_ => IocConfig.CreateJsonMediaTypeFormatter());
            services.AddSingleton(_ => new JsonConverterCollection { new DbGeographyConverter() });
            services.AddSingleton(provider =>
            {
                var config = new CacheConfig(provider.GetRequiredService<IApplicationConfiguration>())
                {
                    IsExceptionPropagationEnabled = true
                };
                if (string.IsNullOrWhiteSpace(config.CacheDomain))
                {
                    throw new InvalidOperationException("Configure Environment before using the application cache.");
                }
                if (config.IsCentralCacheEnabled && string.IsNullOrWhiteSpace(config.ConnectionString))
                {
                    throw new InvalidOperationException("Configure ConnectionStrings:Redis before using the hosted application cache.");
                }
                return config;
            });
            services.AddSingleton<ICacheAccessor>(provider => new CacheAccessor(
                provider.GetRequiredService<JsonConverterCollection>(), provider.GetRequiredService<CacheConfig>()));
            services.AddScoped<IClientStorage, BrowserClientStorage>();
            foreach (var name in new[] { "Texuna", "Lookup", "GovernorSearch" })
            {
                services.AddKeyedScoped<HttpClient>(name, (provider, _) => provider.GetRequiredService<IHttpClientFactory>().CreateClient(name));
            }
            services.AddScoped(provider => CreateWrapper(provider, "Texuna"));
            services.AddScoped<IHttpClientWrapper>(provider => provider.GetRequiredService<HttpClientWrapper>());
            services.AddKeyedScoped<HttpClientWrapper>("Lookup", (provider, _) => CreateWrapper(provider, "Lookup"));
            services.AddKeyedScoped<HttpClientWrapper>("GovernorSearch", (provider, _) => CreateWrapper(provider, "GovernorSearch"));

            services.AddScoped<ISecurityService, SecurityApiService>();
            services.AddScoped(provider => new LookupApiService(provider.GetRequiredKeyedService<HttpClientWrapper>("Lookup"),
                provider.GetRequiredService<ISecurityService>()));
            services.AddScoped<ILookupService>(provider => provider.GetRequiredService<LookupApiService>());
            services.AddScoped<IUserDependentLookupService>(provider => provider.GetRequiredService<LookupApiService>());
            services.AddScoped<ICachedLookupService, CachedLookupService>();
            services.AddScoped<IEstablishmentReadService, EstablishmentReadApiService>();
            services.AddScoped<IEstablishmentWriteService, EstablishmentWriteApiService>();
            services.AddScoped<IEstablishmentDownloadService, EstablishmentDownloadApiService>();
            services.AddScoped<IGroupReadService, GroupReadApiService>();
            services.AddScoped<IGroupsWriteService, GroupsWriteApiService>();
            services.AddScoped<IGroupDownloadService, GroupDownloadApiService>();
            services.AddScoped<IGovernorsReadService>(provider => new GovernorsReadApiService(
                provider.GetRequiredService<HttpClientWrapper>(), provider.GetRequiredKeyedService<HttpClientWrapper>("GovernorSearch"),
                provider.GetRequiredService<IEstablishmentReadService>()));
            services.AddScoped<IGovernorsWriteService, GovernorsWriteApiService>();
            services.AddScoped<IGovernorDownloadService, GovernorDownloadApiService>();
            services.AddScoped<IDownloadsService, DownloadsApiService>();
            services.AddScoped<IApprovalService, ApprovalService>();
            services.AddScoped<IChangeHistoryService, ChangeHistoryService>();

            services.AddSingleton(_ => AutoMapperWebConfiguration.CreateMapper());
            services.AddScoped<IResourcesHelper, ResourcesHelper>();
            services.AddScoped<IGovernorsGridViewModelFactory, GovernorsGridViewModelFactory>();
            services.AddScoped<LayoutHelper>();
            services.AddScoped<ILayoutHelper>(provider => provider.GetRequiredService<LayoutHelper>());
            services.AddScoped<IPlacesLookupService, PlacesLookupService>();
            services.AddScoped<IDataQualityReadService, DataQualityReadService>();
            services.AddScoped<IDataQualityWriteService, DataQualityWriteService>();
            services.AddScoped<ISqlLaNameCodeRepository, SqlLaNameCodeRepository>();
            services.AddSingleton<ILaNameCodeFileGenerator, LaNameCodeFileGenerator>();

            services.AddSingleton(provider =>
            {
                var value = provider.GetRequiredService<IApplicationConfiguration>().GetConnectionString("DataConnectionString");
                if (string.IsNullOrWhiteSpace(value) || !CloudStorageAccount.TryParse(value, out var account))
                {
                    throw new InvalidOperationException("Configure ConnectionStrings:DataConnectionString before using blob content.");
                }
                return account;
            });
            services.AddScoped<IBlobService, BlobService>();
        }

        private static HttpClientWrapper CreateWrapper(IServiceProvider provider, string name)
        {
            return new HttpClientWrapper(provider.GetRequiredKeyedService<HttpClient>(name),
                provider.GetRequiredService<JsonMediaTypeFormatter>(), provider.GetRequiredService<IClientStorage>(),
                provider.GetRequiredService<IApplicationConfiguration>(), provider.GetRequiredService<ILogger<HttpClientWrapper>>());
        }
    }
}
