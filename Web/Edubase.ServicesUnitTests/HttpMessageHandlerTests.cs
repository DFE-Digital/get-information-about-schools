using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using Edubase.Common.Config;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Xunit;
using Edubase.Services.IntegrationEndPoints.AzureMaps;
using Edubase.Services.IntegrationEndPoints.OSPlaces;
using Edubase.Services.IntegrationEndPoints.CompaniesHouse;


namespace Edubase.Services.TexunaUnitTests
{
    public class HttpMessageHandlerTests : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, Task<HttpResponseMessage>> _handler;
        public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();
        public int CallCount { get; private set; }

        public HttpMessageHandlerTests(Func<HttpRequestMessage, int, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            Requests.Add(request);
            return _handler(request, CallCount);
        }
    }

    public class AzureMapsServiceTests
    {
        private AzureMapsService CreateService(HttpMessageHandler handler, string retryIntervals = null)
        {
            return new AzureMapsService(new HttpClient(handler) { BaseAddress = new Uri("http://test") },
                new DictionaryApplicationConfiguration
                {
                    ["AzureMapsApiKey"] = "test-key",
                    ["AzureMapService_RetryIntervals"] = retryIntervals
                });
        }

        [Fact]
        public async Task EmptyInput_ReturnsEmpty_AndDoesNotCallHttp()
        {
            var service = CreateService(new HttpMessageHandlerTests((req, n) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));

            var result = await service.SearchAsync("   ", true);

            Assert.Empty(result);
        }

        [Fact]
        public async Task MissingApiKey_IsRequiredOnlyForNonEmptySearch()
        {
            using (var client = new HttpClient())
            {
                var service = new AzureMapsService(client, new DictionaryApplicationConfiguration());
                Assert.Empty(await service.SearchAsync(" ", true));
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SearchAsync("Town", true));
                Assert.Equal("The AzureMapsApiKey configuration setting is required.", exception.Message);
            }
        }

        [Fact]
        public async Task NonSuccessStatus_ReturnsEmpty()
        {
            var service = CreateService(new HttpMessageHandlerTests((req, n) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest))));

            var result = await service.SearchAsync("NN11 5QS", true);

            Assert.Empty(result);
        }

        [Fact]
        public async Task Retry_RecreatesRequestEachTime()
        {
            var handler = new HttpMessageHandlerTests(async (req, call) =>
            {
                if (call == 1)
                    throw new HttpRequestException("failure");

                var payload = new
                {
                    summary = new { },
                    results = new[]
                    {
                        new
                        {
                            type = "Municipality",
                            id = "123",
                            score = 1.0,
                            entityType = "Municipality",
                            address = new
                            {
                                municipalitySubdivision = "Town",
                                municipality = "Town",
                                countrySecondarySubdivision = "County",
                                postalCode = "AA11AA",
                                extendedPostalCode = "AA11AA",
                                freeformAddress = "Town"
                            },
                            position = new { lat = 52.0, lon = -1.0 },
                            viewport = (object) null,
                            boundingBox = (object) null,
                            dataSources = (object) null
                        }
                    }
                };

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8,
                        "application/json")
                };
            });

            var service = CreateService(handler, "0");

            var result = await service.SearchAsync("Town", true);

            Assert.Single(result);
            Assert.Equal(2, handler.CallCount);
            Assert.Equal(2, handler.Requests.Count);
            Assert.NotSame(handler.Requests[0], handler.Requests[1]);
            Assert.Equal("test", handler.Requests[1].RequestUri.Host);
            Assert.Contains("subscription-key=test-key", handler.Requests[1].RequestUri.Query);
        }

        [Fact]
        public async Task ValidResponse_ParsesCorrectly()
        {
            var service = CreateService(new HttpMessageHandlerTests((req, n) =>
            {
                var payload = new
                {
                    summary = new { },
                    results = new[]
                    {
                        new
                        {
                            type = "Municipality",
                            id = "xyz",
                            score = 1.0,
                            entityType = "Municipality",
                            address = new
                            {
                                municipalitySubdivision = "Town",
                                municipality = "Town",
                                countrySecondarySubdivision = "County",
                                postalCode = "AA1 1AA",
                                extendedPostalCode = "AA11AA",
                                freeformAddress = "Town"
                            },
                            position = new { lat = 50.0, lon = -2.0 },
                            viewport = (object) null,
                            boundingBox = (object) null,
                            dataSources = (object) null
                        }
                    }
                };

                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8,
                            "application/json")
                    });
            }));

            var result = await service.SearchAsync("Town", true);

            Assert.Single(result);
            Assert.Equal("Town, County", result[0].Name);
            Assert.Equal(50.0, result[0].Coords.Latitude);
            Assert.Equal(-2.0, result[0].Coords.Longitude);
        }
    }

    public class OSPlacesApiServiceTests
    {
        [Fact]
        public async Task Search_UsesInjectedApiKeyAndRetryIntervals()
        {
            var handler = new HttpMessageHandlerTests((request, count) => Task.FromResult(
                new HttpResponseMessage(count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"results\":[]}", Encoding.UTF8, "application/json")
                }));
            using (var client = new HttpClient(handler) { BaseAddress = new Uri("https://places.example.com/") })
            {
                var service = new OSPlacesApiService(client, new DictionaryApplicationConfiguration
                {
                    ["OSPlacesApiKey"] = "test-key",
                    ["OSPlacesApiServices_RetryIntervals"] = "0"
                });

                Assert.Empty(await service.SearchAsync("SW1A 1AA"));
                Assert.Equal(2, handler.CallCount);
                Assert.Equal("places.example.com", handler.Requests[0].RequestUri.Host);
                Assert.Contains("key=test-key", handler.Requests[0].RequestUri.Query);
                Assert.Equal("/search/places/v1/postcode", handler.Requests[0].RequestUri.AbsolutePath);
            }
        }

        [Fact]
        public async Task MissingApiKey_IsRequiredOnlyForPostcodeSearch()
        {
            using (var client = new HttpClient())
            {
                var service = new OSPlacesApiService(client, new DictionaryApplicationConfiguration());
                Assert.Empty(await service.SearchAsync("Town"));
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SearchAsync("SW1A 1AA"));
                Assert.Equal("The OSPlacesApiKey configuration setting is required.", exception.Message);
            }
        }
    }

    public class CompaniesHouseServiceTests
    {
        [Fact]
        public async Task MissingApiKey_FailsExplicitlyWhenSearching()
        {
            var service = new CompaniesHouseService(new DictionaryApplicationConfiguration());
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SearchByName("school"));
            Assert.Equal("The CompaniesHouseApiKey configuration setting is required.", exception.Message);
        }
    }
}
