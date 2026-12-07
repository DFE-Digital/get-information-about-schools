using System;
using Xunit;
using Edubase.Services.IntegrationEndPoints;
using Edubase.Common.Config;
using Polly.Timeout;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Threading;
using Polly;

namespace Edubase.ServicesUnitTests.IntegrationEndPoints
{
    public class PollyUtilTests
    {
        [Fact]
        public void CreateRetryPolicy_ReturnsNoOpPolicy_WhenNullIntervalsPassedIn()
        {
            var policy = PollyUtil.CreateRetryPolicy(null, "", new DictionaryApplicationConfiguration());
            Assert.IsAssignableFrom<IAsyncPolicy<HttpResponseMessage>>(policy);
        }

        [Fact]
        public void CreateRetryPolicy_ReturnsNoOpPolicy_WhenEmptyIntervalsPassedIn()
        {
            var policy = PollyUtil.CreateRetryPolicy(new TimeSpan[0], "", new DictionaryApplicationConfiguration());
            Assert.IsAssignableFrom<IAsyncPolicy<HttpResponseMessage>>(policy);
        }

        [Fact]
        public void CreateRetryPolicy_ReturnsPolicyWrap_WhenIntervalsPassedIn()
        {
            var retryIntervals = new[] { TimeSpan.FromSeconds(1) };
            var settingsKey = "AzureMapService_Timeout";

            var policy = PollyUtil.CreateRetryPolicy(retryIntervals, settingsKey, new DictionaryApplicationConfiguration());

            Assert.NotNull(policy);
            Assert.IsAssignableFrom<IAsyncPolicy<HttpResponseMessage>>(policy);
        }

        // Note: Polly doesn't expose the timeout settings once the policy is created
        // Note: Due to pipeline issues we are not measuring with precise timing, but asserting on the occurrence of 'TimeoutRejectedException'
        [Fact]
        public async Task CreateTimeoutPolicy_ShouldTriggerTimeout()
        {
            var validKey = "AzureMapService_Timeout";
            var configuration = new DictionaryApplicationConfiguration { [validKey] = "5" };

            var policy = PollyUtil.CreateTimeoutPolicy(validKey, configuration);

            Func<CancellationToken, Task<HttpResponseMessage>> operation = async (ct) =>
            {
                await Task.Delay(6000, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            };

            await Assert.ThrowsAsync<TimeoutRejectedException>(async () =>
                await policy.ExecuteAsync(operation, CancellationToken.None));
            Assert.NotNull(policy);
        }

        [Fact]
        public async Task CreateRetryPolicy_DefaultsTo10Seconds()
        {
            var invalidKey = "InvalidAzureMapService_Timeout";
            var configuration = new DictionaryApplicationConfiguration { [invalidKey] = "invalid" };

            var policy = PollyUtil.CreateTimeoutPolicy(invalidKey, configuration);

            var sw = Stopwatch.StartNew();
            Exception thrownException = null;
            try
            {
                await policy.ExecuteAsync(async (ct) =>
                {
                    await Task.Delay(11000, ct);
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                thrownException = ex;
            }

            sw.Stop();

            Assert.NotNull(policy);
            Assert.IsType<TimeoutRejectedException>(thrownException);
            Assert.True(sw.Elapsed.Seconds >= 10 && sw.Elapsed.Seconds < 12, $"Timeout expected Elapsed >= 10 && Elapsed < 12 Actual: {sw.Elapsed.Seconds}");
        }

        [Fact]
        public void CsvSecondsToTimeSpans_ReturnsCorrectTimeSpans()
        {
            var csvSeconds = "1,2,2,3,4,0";
            var timeSpans = PollyUtil.CsvSecondsToTimeSpans(csvSeconds);

            Assert.Equal(6, timeSpans.Length);

            Assert.Equal(TimeSpan.FromSeconds(1), timeSpans[0]);
            Assert.Equal(TimeSpan.FromSeconds(2), timeSpans[1]);
            Assert.Equal(TimeSpan.FromSeconds(2), timeSpans[2]);
            Assert.Equal(TimeSpan.FromSeconds(3), timeSpans[3]);
            Assert.Equal(TimeSpan.FromSeconds(4), timeSpans[4]);
            Assert.Equal(TimeSpan.FromSeconds(0), timeSpans[5]);
        }

        [Fact]
        public void CsvSecondsToTimeSpans_SingleNumberIsAcceptedAsValidInput()
        {
            var csvSeconds = "100";
            var timeSpans = PollyUtil.CsvSecondsToTimeSpans(csvSeconds);

            Assert.Single(timeSpans);
            Assert.Equal(TimeSpan.FromSeconds(100), timeSpans[0]);
        }

        [Fact]
        public void CsvSecondsToTimeSpans_CommaSeparatedNumbersAreAcceptedAsValidInput()
        {
            var csvSeconds = "100,101";
            var timeSpans = PollyUtil.CsvSecondsToTimeSpans(csvSeconds);

            Assert.Equal(2, timeSpans.Length);
            Assert.Equal(TimeSpan.FromSeconds(100), timeSpans[0]);
            Assert.Equal(TimeSpan.FromSeconds(101), timeSpans[1]);
        }

        [Fact]
        public void CsvSecondsToTimeSpans_ZeroIsAcceptedAsValidInput()
        {
            var csvSeconds = "0";
            var timeSpans = PollyUtil.CsvSecondsToTimeSpans(csvSeconds);

            Assert.Single(timeSpans);
            Assert.Equal(TimeSpan.FromSeconds(0), timeSpans[0]);
        }

        [Theory]
        [InlineData("", 0)]
        [InlineData("abc", 0)]
        [InlineData("abc,1,2", 2)]
        [InlineData("1,abc,2", 2)]
        [InlineData("1,2,abc", 2)]
        [InlineData("1,2,,3", 3)]
        [InlineData("1,2,*@&#,3", 3)]
        public void CsvSecondsToTimeSpans_WhenNonNumericInputs_InvalidInputsFilteredFromOutputTimeSpans(
            string csvSeconds, int expectedCount)
        {
            var timeSpans = PollyUtil.CsvSecondsToTimeSpans(csvSeconds);
            Assert.Equal(expectedCount, timeSpans.Length);
        }

        [Theory]
        [InlineData("-1", 0)]
        [InlineData("0,-1", 1)]
        [InlineData("-1,2", 1)]
        [InlineData("1,-2", 1)]
        [InlineData("-1,-2", 0)]
        [InlineData("1,-2,3", 2)]
        [InlineData("-1,-2,-3", 0)]
        public void CsvSecondsToTimeSpans_WhenNegativeInputs_InvalidInputsFilteredFromOutputTimeSpans(
            string csvSeconds, int expectedCount)
        {
            var timeSpans = PollyUtil.CsvSecondsToTimeSpans(csvSeconds);
            Assert.Equal(expectedCount, timeSpans.Length);
        }

        [Fact]
        public async Task CreateRetryPolicy_ShouldHandleTimeoutRejectedException_WhenTimeout()
        {
            var retryIntervals = new[] { TimeSpan.FromMilliseconds(10) };
            var settingsKey = "TestTimeoutSetting";
            var configuration = new DictionaryApplicationConfiguration { [settingsKey] = "1" };

            var policy = PollyUtil.CreateRetryPolicy(retryIntervals, settingsKey, configuration);

            var attempts = 0;
            await Assert.ThrowsAsync<TimeoutRejectedException>(() => policy.ExecuteAsync(() =>
            {
                attempts++;
                return Task.FromException<HttpResponseMessage>(new TimeoutRejectedException());
            }));
            Assert.Equal(2, attempts);
         }

        [Fact]
        public async Task CreateRetryPolicy_ShouldRetry_OnHttpRequestException()
        {
            var retryIntervals = new[] { TimeSpan.FromMilliseconds(10) };
            var policy = PollyUtil.CreateRetryPolicy(retryIntervals, "TestTimeoutSetting", new DictionaryApplicationConfiguration());

            var attempts = 0;

            await Assert.ThrowsAsync<HttpRequestException>(() =>
                policy.ExecuteAsync(async () =>
                {
                    attempts++;
                    throw new HttpRequestException("Simulated failure");
                }));

            Assert.True(attempts > 1);
        }

        [Fact]
        public async Task CreateRetryPolicy_ShouldThrowTimeoutRejectedException_WhenOperationExceedsTimeout()
        {
            var configuration = new DictionaryApplicationConfiguration { ["TestTimeoutSetting"] = "1" };
            var retryIntervals = new[] { TimeSpan.FromMilliseconds(10) };
            var policy = PollyUtil.CreateRetryPolicy(retryIntervals, "TestTimeoutSetting", configuration);

            await Assert.ThrowsAsync<TimeoutRejectedException>(() =>
                policy.ExecuteAsync(async () =>
                {
                    await Task.Delay(2000);
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }));
        }

        [Fact]
        public async Task CreateRetryPolicy_ShouldCancel_WhenUserCancellationRequested()
        {
            var configuration = new DictionaryApplicationConfiguration { ["TestTimeoutSetting"] = "10" };
            var retryIntervals = new[] { TimeSpan.FromMilliseconds(10) };
            var policy = PollyUtil.CreateRetryPolicy(retryIntervals, "TestTimeoutSetting", configuration);

            using (var cts = new CancellationTokenSource())
            {
                cts.CancelAfter(50);

                await Assert.ThrowsAsync<TaskCanceledException>(async () =>
                {
                    await policy.ExecuteAsync(async ct =>
                    {
                        await Task.Delay(1000, ct);
                        return new HttpResponseMessage(HttpStatusCode.OK);
                    }, cts.Token);
                });
            }
        }
    }
}
