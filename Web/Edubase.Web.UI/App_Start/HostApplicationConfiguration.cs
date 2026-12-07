using System;
using Edubase.Common.Config;
using Microsoft.Extensions.Configuration;

namespace Edubase.Web.UI.App_Start
{
    public sealed class HostApplicationConfiguration : IApplicationConfiguration
    {
        private readonly IConfiguration _configuration;

        public HostApplicationConfiguration(IConfiguration configuration)
        {
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        }

        public string Get(string name) => _configuration[name];

        public string GetConnectionString(string name) => _configuration.GetConnectionString(name);
    }
}
