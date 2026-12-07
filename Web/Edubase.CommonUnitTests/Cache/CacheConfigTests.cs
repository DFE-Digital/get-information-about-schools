using System;
using System.Configuration;
using System.IO;
using System.Security;
using System.Threading.Tasks;
using Edubase.Common.Cache;
using Edubase.Common.Config;
using Newtonsoft.Json;
using Xunit;

namespace Edubase.CommonUnitTests.Cache
{
    public class CacheConfigTests
    {
        [Fact]
        public async Task HostedCacheConnectionFailuresPropagateWhenEnabled()
        {
            var configuration = new DictionaryApplicationConfiguration();
            configuration["Environment"] = "dev";
            var config = new CacheConfig(configuration) { IsExceptionPropagationEnabled = true };
            using (var accessor = new CacheAccessor(new JsonConverterCollection(), config))
            {
                var exception = await Assert.ThrowsAsync<Exception>(() => accessor.InitialiseIfNecessaryAsync());

                Assert.Equal("Cache server connection string was not set", exception.Message);
                Assert.Equal(CacheAccessor.State.NotConnected, accessor.Status);
            }
        }

        [Theory]
        [InlineData("localdev", false)]
        [InlineData("dev", true)]
        public void InjectedConfigurationControlsRedisAndCacheDomain(string environment, bool centralCache)
        {
            var configuration = new DictionaryApplicationConfiguration();
            configuration["Environment"] = environment;
            configuration.SetConnectionString("Redis", "test-cache.invalid:6379");

            var config = new CacheConfig(configuration);

            Assert.Equal("test-cache.invalid:6379", config.ConnectionString);
            Assert.Equal(centralCache, config.IsCentralCacheEnabled);
            var domain = centralCache ? environment : environment + "_" + Environment.MachineName.ToLower();
            Assert.Equal(domain, config.CacheDomain);
            Assert.Equal(domain + "_testkey", config.ProcessKey("testkey"));
        }

        [Fact]
        public void ConstructorUsesExpectedDefaultsWhenSettingsAreMissing()
        {
            ConfigurationManager.AppSettings["Environment"] = string.Empty;

            var config = new CacheConfig();

            Assert.Null(config.ConnectionString);
            Assert.Equal(string.Empty, config.CacheDomain);
            Assert.True(config.IsCentralCacheEnabled);
            Assert.True(config.IsDistributedCachingEnabled);
            Assert.True(config.IsPayloadCompressionEnabled);
            Assert.False(config.IsAuditingEnabled);
            Assert.False(config.IsExceptionPropagationEnabled);
            Assert.False(string.IsNullOrEmpty(config.Name));
            Assert.Equal("testkey",config.ProcessKey("testkey"));
        }

        [Fact]
        public void ConstructorUsesDevSettings()
        {
            ConfigurationManager.AppSettings["Environment"] = "dev";

            var config = new CacheConfig();

            Assert.Null(config.ConnectionString);
            Assert.Equal("dev", config.CacheDomain);
            Assert.True(config.IsCentralCacheEnabled);
            Assert.True(config.IsDistributedCachingEnabled);
            Assert.True(config.IsPayloadCompressionEnabled);
            Assert.False(config.IsAuditingEnabled);
            Assert.False(config.IsExceptionPropagationEnabled);
            Assert.False(string.IsNullOrEmpty(config.Name));
            Assert.Equal("dev_testkey", config.ProcessKey("testkey"));
        }

        [Fact]
        public void ConstructorUsesLocalDevSettings()
        {
            ConfigurationManager.AppSettings["Environment"] = "localdev";

            var config = new CacheConfig();

            Assert.Null(config.ConnectionString);
            Assert.Equal($"localdev_{ Environment.MachineName.ToLower()}", config.CacheDomain);
            Assert.False(config.IsCentralCacheEnabled);
            Assert.True(config.IsDistributedCachingEnabled);
            Assert.True(config.IsPayloadCompressionEnabled);
            Assert.False(config.IsAuditingEnabled);
            Assert.False(config.IsExceptionPropagationEnabled);
            Assert.False(string.IsNullOrEmpty(config.Name));
            Assert.Equal($"localdev_{Environment.MachineName.ToLower()}_testkey", config.ProcessKey("testkey"));
        }
    }
}
