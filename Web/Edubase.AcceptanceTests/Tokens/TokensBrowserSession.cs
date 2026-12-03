using Edubase.AcceptanceTests.Configuration;
using Microsoft.Playwright;

namespace Edubase.AcceptanceTests.Tokens
{
    /// <summary>
    /// Owns the lifetime of the Playwright browser used by one Tokens scenario:
    /// start it, expose the page, record a trace, and tidy everything up afterwards.
    /// </summary>
    internal sealed class TokensBrowserSession
    {
        private readonly Settings settings;
        private IPlaywright? playwright;
        private IBrowser? browser;

        internal TokensBrowserSession(Settings settings)
        {
            this.settings = settings;
        }

        internal IBrowserContext? Context { get; private set; }

        internal IPage? Page { get; private set; }

        /// <summary>Launches Chromium, creates a context with tracing switched on and opens a blank page.</summary>
        internal async Task StartAsync()
        {
            playwright = await Playwright.CreateAsync();
            browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = !IsHeadedRequested() });

            Context = await browser.NewContextAsync(TokensBrowserContextOptions.Create(settings));
            Context.SetDefaultTimeout(30_000);
            Context.SetDefaultNavigationTimeout(60_000);
            await Context.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true, Sources = true });

            Page = await Context.NewPageAsync();
        }

        /// <summary>
        /// Stops tracing. When the scenario failed, a screenshot and a trace zip are saved to a unique
        /// artifacts folder (its path is written to the console); otherwise the trace is discarded.
        /// </summary>
        internal async Task StopTracingAsync(bool scenarioFailed)
        {
            if (Context == null)
                return;

            if (scenarioFailed && Page != null)
            {
                var artifacts = Path.Join(AppContext.BaseDirectory, "Tokens", "artifacts", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(artifacts);
                await Page.ScreenshotAsync(new() { Path = Path.Join(artifacts, "failure.png"), FullPage = true });
                await Context.Tracing.StopAsync(new() { Path = Path.Join(artifacts, "trace.zip") });
                Console.WriteLine($"Tokens browser failure artifacts: {artifacts}");
            }
            else
            {
                await Context.Tracing.StopAsync();
            }
        }

        /// <summary>Closes the context, the browser and Playwright. Each step runs even if an earlier one throws.</summary>
        internal async Task CloseAsync()
        {
            try
            {
                if (Context != null)
                    await Context.CloseAsync();
            }
            finally
            {
                try
                {
                    if (browser != null)
                        await browser.CloseAsync();
                }
                finally
                {
                    playwright?.Dispose();
                }
            }
        }

        // Set the GIAS_TOKENS_HEADED environment variable to "true" to watch the browser while debugging.
        private static bool IsHeadedRequested() =>
            string.Equals(Environment.GetEnvironmentVariable("GIAS_TOKENS_HEADED"), "true", StringComparison.OrdinalIgnoreCase);
    }
}
