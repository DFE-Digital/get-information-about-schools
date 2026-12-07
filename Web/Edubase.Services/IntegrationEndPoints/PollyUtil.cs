using System;
using Edubase.Common.Config;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Polly;
using Polly.Timeout;

namespace Edubase.Services.IntegrationEndPoints
{
    public static class PollyUtil
    {
        /// <summary>
        /// Creates a retry + timeout policy
        /// </summary>
        /// <param name="retryIntervals">Array of retry intervals (seconds).</param>
        /// <param name="settingsKey">key for timeout seconds.</param>
        /// <param name="configuration">Application configuration.</param>
        /// <returns>
        /// A combined policy that retries faults and times out safely.
        /// </returns>
        public static IAsyncPolicy<HttpResponseMessage> CreateRetryPolicy(TimeSpan[] retryIntervals, string settingsKey, IApplicationConfiguration configuration)
        {
            var timeoutPolicy = CreateTimeoutPolicy(settingsKey, configuration);

            if (retryIntervals is null || retryIntervals.Length == 0)
            {
                return timeoutPolicy;
            }

            // Retry on network faults and timeouts
            var retryPolicy = Policy<HttpResponseMessage>
                .Handle<HttpRequestException>()
                .Or<TaskCanceledException>()
                .Or<TimeoutRejectedException>()
                .OrResult(r =>
                    r.StatusCode == HttpStatusCode.RequestTimeout ||
                    (int)r.StatusCode == 429 ||
                    (int)r.StatusCode >= 500)
                .WaitAndRetryAsync(retryIntervals);

            return Policy.WrapAsync(retryPolicy, timeoutPolicy);
        }

        /// <summary>
        /// Creates a timeout policy that cancels requests exceeding the configured time limit.
        /// </summary>
        /// <param name="settingsKey">Configuration key for timeout duration in seconds.</param>
        /// <param name="configuration">Application configuration.</param>
        /// <returns>An asynchronous timeout policy for HTTP calls.</returns>
        public static IAsyncPolicy<HttpResponseMessage> CreateTimeoutPolicy(string settingsKey, IApplicationConfiguration configuration)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));

            if (!int.TryParse(configuration.Get(settingsKey), out var timeoutSeconds))
            {
                timeoutSeconds = 10;
            }

            return Policy.TimeoutAsync<HttpResponseMessage>(
                TimeSpan.FromSeconds(timeoutSeconds),
                TimeoutStrategy.Pessimistic);
        }

        /// <summary>
        /// Converts a comma-separated string of seconds into an array of TimeSpans.
        /// The string should only contain non-negative integer values.
        /// <list type="bullet">
        ///     <item>Where non-integer or negative integer values are found, they are ignored.</item>
        ///     <item>Note that this may result in an empty array.</item>
        /// </list>
        /// </summary>
        /// <param name="csvSeconds">Comma-separated string of seconds.</param>
        /// <returns>An array of TimeSpans converted from the provided string.</returns>
        public static TimeSpan[] CsvSecondsToTimeSpans(string csvSeconds)
        {
            if (string.IsNullOrWhiteSpace(csvSeconds))
            {
                return Array.Empty<TimeSpan>();
            }

            return csvSeconds.Split(',')
                .Select(x => x.Trim())
                .Where(x => int.TryParse(x, out var s) && s >= 0)
                .Select(x => TimeSpan.FromSeconds(int.Parse(x)))
                .ToArray();
        }
    }
}
