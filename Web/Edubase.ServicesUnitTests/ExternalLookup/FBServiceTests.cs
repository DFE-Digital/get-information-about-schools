using System;
using System.Net;
using System.Runtime.Caching;
using System.Threading.Tasks;
using Edubase.Common.Config;
using Edubase.Services.TexunaUnitTests;
using System.Net.Http;
using Xunit;

namespace Edubase.Services.ExternalLookup.UnitTests
{
    public class FBServiceTests
    {
        private readonly DictionaryApplicationConfiguration _configuration = new DictionaryApplicationConfiguration
        {
            ["FinancialBenchmarkingApiURL"] = "https://example.com/",
            ["FinancialBenchmarkingURL"] = "https://public.example.com/",
            ["FBService_Timeout"] = "2"
        };

        [Theory]
        [InlineData(1, FbType.School, "https://example.com/api/schoolstatus/1")]
        [InlineData(1, FbType.Federation, "https://example.com/api/federationstatus/1")]
        [InlineData(1, FbType.Trust, "https://example.com/api/truststatus/1")]
        public void ApiUrl_ReturnsCorrectUrl(int? lookupId, FbType lookupType, string expectedUrl)
        {
            var client = new HttpClient();
            var subject = new FBService(client, _configuration);
            var apiUrl = subject.ApiUrl(lookupId, lookupType);
            Assert.Equal(expectedUrl, apiUrl);
        }

        [Theory]
        [InlineData(FbType.School, "school/detail?urn=123")]
        [InlineData(FbType.Federation, "federation?fuid=123")]
        [InlineData(FbType.Trust, "Trust?companyNo=123")]
        public void PublicUrl_UsesInjectedPublicAddress(FbType lookupType, string expectedPath)
        {
            using (var client = new HttpClient())
            {
                var subject = new FBService(client, _configuration);
                Assert.Equal("https://public.example.com/" + expectedPath, subject.PublicURL(123, lookupType));
            }
        }

        [Theory]
        [InlineData("0", 2)]
        [InlineData("1", 1)]
        [InlineData(null, 1)]
        public async Task CheckExists_UsesInjectedCacheHours(string cacheHours, int expectedRequests)
        {
            var urn = Guid.NewGuid().GetHashCode();
            var key = $"sfb-School-{urn}";
            _configuration["FinancialBenchmarkingCacheHours"] = cacheHours;
            var handler = new HttpMessageHandlerTests((request, count) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

            try
            {
                using (var client = new HttpClient(handler))
                {
                    var subject = new FBService(client, _configuration);
                    Assert.True(await subject.CheckExists(urn, FbType.School));
                    Assert.True(await subject.CheckExists(urn, FbType.School));
                    Assert.Equal(expectedRequests, handler.CallCount);
                }
            }
            finally
            {
                MemoryCache.Default.Remove(key);
            }
        }
    }

    public class FSCPDServiceTests
    {
        [Theory]
        [InlineData(false, "school")]
        [InlineData(true, "multi-academy-trust")]
        public void PublicUrl_UsesClientAddressWithoutRequiringOtherSettings(bool mat, string collection)
        {
            using (var client = new HttpClient { BaseAddress = new Uri("https://compare.example.com/") })
            {
                var service = new FSCPDService(client, new DictionaryApplicationConfiguration());
                Assert.Equal($"https://compare.example.com/{collection}/123/school", service.PublicURL(123, "School", mat));
            }
        }
    }
}
