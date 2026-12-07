using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Formatting;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Edubase.Common.Config;
using Edubase.Services.Core;
using Edubase.Services.Exceptions;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Serialization;
using Xunit;

namespace Edubase.Services.TexunaUnitTests.Core
{
    public class HttpClientWrapperContractTests
    {
        [Theory]
        [InlineData("application/json", true)]
        [InlineData("application/json; charset=utf-8", true)]
        [InlineData("text/html", false)]
        [InlineData("text/plain", false)]
        public async Task GetAsync_PreservesFrameworkResponseContentTypeContract(string contentType, bool accepted)
        {
            var wrapper = CreateWrapper(new Handler((request, token) =>
            {
                Assert.Null(request.Content);
                Assert.Empty(request.Headers.Accept);
                var response = JsonResponse(HttpStatusCode.OK, "{\"secretValue\":\"test\"}");
                response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
                return Task.FromResult(response);
            }), new CapturingLogger());

            if (accepted)
            {
                var result = await wrapper.GetAsync<Payload>("api/items", null);
                Assert.True(result.Success);
                Assert.Equal("test", result.Response.SecretValue);
            }
            else
            {
                var error = await Assert.ThrowsAsync<TexunaApiSystemException>(() => wrapper.GetAsync<Payload>("api/items", null));
                Assert.Contains("invalid content type", error.Message);
                Assert.Contains(contentType, error.Message);
                Assert.Contains("200", error.Message);
            }
        }

        private const string Secret = "test-secret-not-for-telemetry";
        private const string ClientIp = "192.0.2.10";
        private const string OverrideIp = "192.0.2.20";

        [Theory]
        [InlineData(null, ClientIp)]
        [InlineData("", ClientIp)]
        [InlineData(OverrideIp, OverrideIp)]
        public async Task CreateRequest_PreservesHeadersAndCamelCasePayload(string sourceOverride, string expectedIp)
        {
            var logger = new CapturingLogger();
            var handler = new Handler((request, token) => Task.FromResult(JsonResponse(HttpStatusCode.OK, "{}")));
            var wrapper = CreateWrapper(handler, logger, sourceOverride);
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, Secret),
                new Claim(ClaimTypes.Name, "not-the-user-id")
            }));

            using var request = await wrapper.CreateHttpRequestMessageAsync(HttpMethod.Post,
                "api/items?credential=" + Secret, principal, new Payload { SecretValue = Secret });

            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("api/items?credential=" + Secret, request.RequestUri.OriginalString);
            Assert.Equal(Secret, Assert.Single(request.Headers.GetValues("sa_user_id")));
            Assert.Equal(expectedIp, Assert.Single(request.Headers.GetValues("X-Source-IP")));
            Assert.Equal("application/json", request.Content.Headers.ContentType.MediaType);
            Assert.Equal("{\"secretValue\":\"" + Secret + "\"}", await request.Content.ReadAsStringAsync());
            Assert.Empty(logger.Entries);
        }

        [Theory]
        [InlineData("sub")]
        [InlineData("name")]
        [InlineData("ANON")]
        [InlineData("blank-user-id")]
        [InlineData("anonymous")]
        public async Task CreateRequest_DoesNotSubstituteNamesOrOtherClaimsForBackendUserId(string identityKind)
        {
            IPrincipal principal = identityKind == "sub"
                ? new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", Secret) }))
                : identityKind == "name"
                    ? new GenericPrincipal(new GenericIdentity(Secret), Array.Empty<string>())
                    : identityKind == "ANON"
                        ? new GenericPrincipal(new GenericIdentity("ANON"), Array.Empty<string>())
                        : identityKind == "blank-user-id"
                            ? new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, " "), new Claim(ClaimTypes.Name, Secret) }))
                    : null;
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromResult(JsonResponse(HttpStatusCode.OK, "{}"))), new CapturingLogger());
            using var request = await wrapper.CreateHttpRequestMessageAsync(HttpMethod.Get, "api/items", principal);
            Assert.Equal("", Assert.Single(request.Headers.GetValues("sa_user_id")));
            Assert.Null(request.Content);
        }

        [Theory]
        [InlineData("POST")]
        [InlineData("PUT")]
        [InlineData("PATCH")]
        [InlineData("DELETE")]
        public async Task MutationRequests_PreserveMethodBodyAndResponseContract(string method)
        {
            var logger = new CapturingLogger();
            var calls = 0;
            var handler = new Handler(async (request, token) =>
            {
                calls++;
                Assert.Equal(method, request.Method.Method);
                Assert.Equal("/api/items", request.RequestUri.AbsolutePath);
                Assert.Equal(Secret, Assert.Single(request.Headers.GetValues("sa_user_id")));
                Assert.Equal(ClientIp, Assert.Single(request.Headers.GetValues("X-Source-IP")));
                Assert.Equal("{\"secretValue\":\"" + Secret + "\"}", await request.Content.ReadAsStringAsync());
                return JsonResponse(HttpStatusCode.OK, "{\"secretValue\":\"" + Secret + "\"}");
            });
            var wrapper = CreateWrapper(handler, logger);
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, Secret) }));
            var payload = new Payload { SecretValue = Secret };
            var uri = "api/items?credential=" + Secret;

            if (method == "POST")
            {
                var result = await wrapper.PostAsync<Payload>(uri, payload, principal);
                Assert.True(result.Success);
                Assert.Equal(Secret, result.Response.SecretValue);
            }
            else if (method == "PUT")
            {
                var result = await wrapper.PutAsync<Payload>(uri, payload, principal);
                Assert.True(result.Success);
                Assert.Equal(Secret, result.Response.SecretValue);
            }
            else if (method == "PATCH")
            {
                Assert.True((await wrapper.PatchAsync(uri, payload, principal)).Success);
            }
            else
            {
                await wrapper.DeleteAsync(uri, payload, principal);
            }

            Assert.Equal(1, calls);
            AssertTelemetry(logger, method, 200, null, LogLevel.Information);
        }

        [Fact]
        public async Task GetAsync_DeserializesResponseAndLogsOnlyMetadata()
        {
            var logger = new CapturingLogger();
            var wrapper = CreateWrapper(new Handler((request, token) =>
            {
                Assert.Equal("Basic", request.Headers.Authorization.Scheme);
                Assert.Equal(Secret, request.Headers.Authorization.Parameter);
                Assert.Null(request.Content);
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, "{\"secretValue\":\"" + Secret + "\"}"));
            }), logger);
            var result = await wrapper.GetAsync<Payload>("api/items?credential=" + Secret, null);
            Assert.True(result.Success);
            Assert.Equal(Secret, result.Response.SecretValue);
            AssertTelemetry(logger, "GET", 200, null, LogLevel.Information);
        }

        [Fact]
        public async Task GetAsync_PreservesNotFoundOptOutAndLogsStatus()
        {
            var logger = new CapturingLogger();
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromResult(JsonResponse(HttpStatusCode.NotFound, Secret))), logger);
            var result = await wrapper.GetAsync<Payload>("api/items?credential=" + Secret, null, false);
            Assert.False(result.Success);
            Assert.Null(result.Response);
            AssertTelemetry(logger, "GET", 404, null, LogLevel.Warning);
        }

        [Theory]
        [InlineData(401, typeof(EduSecurityException))]
        [InlineData(403, typeof(EduSecurityException))]
        [InlineData(404, typeof(TexunaApiNotFoundException))]
        [InlineData(429, typeof(UsageQuotaExceededException))]
        [InlineData(500, typeof(TexunaApiSystemException))]
        public async Task GetAsync_PreservesHttpErrorExceptions(int statusCode, Type expectedException)
        {
            var logger = new CapturingLogger();
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromResult(JsonResponse((HttpStatusCode)statusCode, Secret))), logger);
            var error = await Record.ExceptionAsync(() => wrapper.GetAsync<Payload>("api/items?credential=" + Secret, null));
            Assert.IsType(expectedException, error);
            AssertTelemetry(logger, "GET", statusCode, null, LogLevel.Warning);
        }

        [Fact]
        public async Task PostAsync_PreservesBadRequestValidationErrors()
        {
            var logger = new CapturingLogger();
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromResult(JsonResponse(HttpStatusCode.BadRequest,
                "{\"code\":\"invalid\",\"message\":\"" + Secret + "\",\"fields\":\"secretValue\"}"))), logger);
            var result = await wrapper.PostAsync("api/items?credential=" + Secret, new Payload { SecretValue = Secret }, null);
            Assert.False(result.Success);
            var error = Assert.Single(result.Errors);
            Assert.Equal("invalid", error.Code);
            Assert.Equal(Secret, error.Message);
            Assert.Equal("secretValue", error.Fields);
            AssertTelemetry(logger, "POST", 400, null, LogLevel.Warning);
        }

        [Fact]
        public async Task SendAsync_PropagatesTransportExceptionWithoutLoggingExceptionDetails()
        {
            var logger = new CapturingLogger();
            var original = new HttpRequestException(Secret);
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromException<HttpResponseMessage>(original)), logger);
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/items?credential=" + Secret);
            var error = await Assert.ThrowsAsync<HttpRequestException>(() => wrapper.SendAsync(request));
            Assert.Same(original, error);
            AssertTelemetry(logger, "GET", null, nameof(HttpRequestException), LogLevel.Warning);
        }

        [Fact]
        public async Task SendAsync_TimeoutKeepsSystemExceptionProtocol()
        {
            var logger = new CapturingLogger();
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromException<HttpResponseMessage>(new TaskCanceledException(Secret))), logger);
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/items?credential=" + Secret);
            var error = await Assert.ThrowsAsync<TexunaApiSystemException>(() => wrapper.SendAsync(request));
            Assert.Contains("did not respond in a timely manner", error.Message);
            AssertTelemetry(logger, "GET", null, "Timeout", LogLevel.Warning);
        }

        [Fact]
        public async Task SendAsync_CanceledRequestKeeps499Protocol()
        {
            var logger = new CapturingLogger();
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromException<HttpResponseMessage>(
                new TaskCanceledException(Secret, null, canceled.Token))), logger);
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/items?credential=" + Secret);
            using var response = await wrapper.SendAsync(request);
            Assert.Equal(499, (int)response.StatusCode);
            Assert.Equal("ClientClosedRequest", response.ReasonPhrase);
            Assert.Same(request, response.RequestMessage);
            AssertTelemetry(logger, "GET", 499, "ClientClosedRequest", LogLevel.Warning);
        }

        [Fact]
        public async Task SendAsync_DoesNotSilentlySuppressLoggerFailure()
        {
            var original = new InvalidOperationException("logger failed");
            var logger = new CapturingLogger { Failure = original };
            var wrapper = CreateWrapper(new Handler((request, token) => Task.FromResult(JsonResponse(HttpStatusCode.OK, "{}"))), logger);
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/items");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => wrapper.SendAsync(request));
            Assert.Same(original, error);
        }

        [Fact]
        public async Task ShortConstructors_WorkWithoutGlobalConfigurationOrStorage()
        {
            foreach (var variant in new[] { 1, 2, 3 })
            {
                using var client = new HttpClient(new Handler((request, token) => Task.FromResult(JsonResponse(HttpStatusCode.OK, "{}"))))
                {
                    BaseAddress = new Uri("https://backend.invalid/")
                };
                var wrapper = variant == 1 ? new HttpClientWrapper(client)
                    : variant == 2 ? new HttpClientWrapper(client, new JsonMediaTypeFormatter())
                    : new HttpClientWrapper(client, new JsonMediaTypeFormatter(), new Storage());
                using var request = await wrapper.CreateHttpRequestMessageAsync(HttpMethod.Get, "api/items", null);
                Assert.Equal("", Assert.Single(request.Headers.GetValues("sa_user_id")));
                var values = request.Headers.GetValues("X-Source-IP").ToArray();
                if (variant == 3) Assert.Equal(new[] { ClientIp }, values);
                else Assert.Equal(new[] { "" }, values);
                Assert.True((await wrapper.GetAsync<Payload>("api/items", null)).Success);
            }
        }

        private static HttpClientWrapper CreateWrapper(Handler handler, CapturingLogger logger, string sourceOverride = null)
        {
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://backend.invalid/") };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Secret);
            var formatter = new JsonMediaTypeFormatter();
            formatter.SerializerSettings.ContractResolver = new CamelCasePropertyNamesContractResolver();
            return new HttpClientWrapper(client, formatter, new Storage(), new Configuration(sourceOverride), logger);
        }

        private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body)
        {
            var response = new HttpResponseMessage(statusCode) { Content = new StringContent(body) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            response.Headers.Add("X-Test-Secret", Secret);
            return response;
        }

        private static void AssertTelemetry(CapturingLogger logger, string method, int? statusCode, string failure, LogLevel level)
        {
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(level, entry.Level);
            Assert.Null(entry.Exception);
            Assert.Equal(new[] { "DurationMs", "Failure", "Method", "Path", "StatusCode", "{OriginalFormat}" },
                entry.State.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
            Assert.Equal(method, entry.State["Method"]);
            Assert.Equal("/api/items", entry.State["Path"]);
            Assert.Equal(statusCode, entry.State["StatusCode"]);
            Assert.Equal(failure, entry.State["Failure"]);
            Assert.InRange(Assert.IsType<double>(entry.State["DurationMs"]), 0, double.MaxValue);
            Assert.DoesNotContain(Secret, entry.Message);
            Assert.DoesNotContain(ClientIp, entry.Message);
            Assert.DoesNotContain("backend.invalid", entry.Message);
            Assert.DoesNotContain("?", Assert.IsType<string>(entry.State["Path"]));
            foreach (var value in entry.State.Values)
            {
                Assert.DoesNotContain(Secret, value?.ToString() ?? "");
            }
        }

        public class Payload
        {
            public string SecretValue { get; set; }
        }

        private sealed class Handler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _send;
            public Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) => _send = send;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = await _send(request, cancellationToken);
                response.RequestMessage = request;
                return response;
            }
        }

        private sealed class Configuration : IApplicationConfiguration
        {
            private readonly string _sourceOverride;
            public Configuration(string sourceOverride) => _sourceOverride = sourceOverride;
            public string Get(string name)
            {
                Assert.Equal("xSourceIpOverride", name);
                return _sourceOverride;
            }
            public string GetConnectionString(string name) => throw new InvalidOperationException("Unexpected connection-string read");
        }

        private sealed class Storage : IClientStorage
        {
            public string IPAddress => ClientIp;
            public string Get(string key) => throw new InvalidOperationException("Unexpected storage read");
            public string Save(string key, string value) => throw new InvalidOperationException("Unexpected storage write");
        }

        private sealed class CapturingLogger : ILogger<HttpClientWrapper>
        {
            public List<Entry> Entries { get; } = new List<Entry>();
            public Exception Failure { get; set; }
            public bool IsEnabled(LogLevel logLevel) => true;
            public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
            {
                if (Failure != null) throw Failure;
                Entries.Add(new Entry
                {
                    Level = logLevel,
                    Exception = exception,
                    Message = formatter(state, exception),
                    State = ((IEnumerable<KeyValuePair<string, object>>)state).ToDictionary(pair => pair.Key, pair => pair.Value)
                });
            }
        }

        private sealed class Entry
        {
            public LogLevel Level { get; set; }
            public Exception Exception { get; set; }
            public string Message { get; set; }
            public Dictionary<string, object> State { get; set; }
        }
    }
}
