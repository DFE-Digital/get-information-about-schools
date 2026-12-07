using System;
using Edubase.Common.Config;

namespace Edubase.Common.Cache
{
    public class CacheConfig
    {   
        public string ConnectionString { get; set; }
        
        public string Name { set; get; }

        /// <summary>
        /// Disables the central/redis cache
        /// </summary>
        public bool IsCentralCacheEnabled { get; set; }

        /// <summary>
        /// Whether to distribute the cache into the memory of all the nodes; when disabled, cache operations will operate on the central redis server 
        /// (no in-memory cache)
        /// </summary>
        public bool IsDistributedCachingEnabled { get; set; }

        public bool IsAuditingEnabled { get; set; }

        /// <summary>
        /// When there's a cache set/get event and an exception occurs;
        /// whether to propagate those exceptions.
        /// </summary>
        public bool IsExceptionPropagationEnabled { get; set; }

        public bool IsPayloadCompressionEnabled { get; set; } = true;

        public string CacheDomain { get; set; }

        public CacheConfig() : this(new ApplicationConfigurationFile())
        {
        }

        public CacheConfig(IApplicationConfiguration configuration)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            ConnectionString = configuration.GetConnectionString("Redis");
            Name = "Cache_" + Guid.NewGuid().ToString("N").ToUpper(); // useful for debugging purposes.
            IsDistributedCachingEnabled = true;
            IsAuditingEnabled = false; // useful for debugging purposes.
            IsCentralCacheEnabled = true;
            CacheDomain = configuration.Get("Environment") ?? string.Empty;

            if (CacheDomain.Equals("localdev", StringComparison.OrdinalIgnoreCase))
            {
                // LocalSetup selects localdev: use memory caching rather than remote Redis.
                IsCentralCacheEnabled = false;
                CacheDomain += "_" + Environment.MachineName; //Guid.NewGuid().ToString().Substring(0, 5);
            }

            CacheDomain = CacheDomain?.ToLower();
        }

        internal string ProcessKey(string key) => CacheDomain.Clean() != null && key.Clean() != null ? string.Concat(CacheDomain, "_", key) : key;

        
    }
}
