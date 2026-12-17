using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Edubase.Web.UI.Areas.Groups.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers
{
    public class SearchRouteTests
    {
        [Theory]
        [InlineData("Groups", "GroupSearch", "", "Index")]
        [InlineData("Groups", "GroupSearch", "/Index", "Index")]
        [InlineData("Groups", "GroupSearch", "/results-js", "ResultsPartial")]
        [InlineData("Groups", "GroupSearch", "/PrepareDownload", "PrepareDownload")]
        [InlineData("Groups", "GroupSearch", "/Download", "Download")]
        [InlineData("Groups", "GroupSearch", "/GroupDownloadAjax", "GroupDownloadAjax")]
        [InlineData("Governors", "GovernorSearch", "", "Index")]
        [InlineData("Governors", "GovernorSearch", "/Index", "Index")]
        [InlineData("Governors", "GovernorSearch", "/results-js", "ResultsPartial")]
        [InlineData("Governors", "GovernorSearch", "/PrepareDownload", "PrepareDownload")]
        [InlineData("Governors", "GovernorSearch", "/Download", "Download")]
        [InlineData("Governors", "GovernorSearch", "/GovernorsDownloadAjax", "GovernorsDownloadAjax")]
        public async Task SearchUrlsResolveAndGenerateWithoutAnExtraActionSegment(
            string area, string controller, string suffix, string action)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddControllers().AddApplicationPart(typeof(GroupSearchController).Assembly);
            await using var app = builder.Build();
            app.UseRouting();
            app.Use(async (context, next) =>
            {
                var descriptor = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
                if (descriptor == null)
                {
                    await next(context);
                    return;
                }

                var links = context.RequestServices.GetRequiredService<LinkGenerator>();
                await context.Response.WriteAsJsonAsync(new
                {
                    descriptor.ActionName,
                    descriptor.ControllerName,
                    Path = links.GetPathByAction(descriptor.ActionName, descriptor.ControllerName,
                        new { area = descriptor.RouteValues["area"] })
                });
            });
            app.MapControllers();
            await app.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            using var response = await client.GetAsync($"/{area}/Search{suffix}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(action, result.GetProperty("actionName").GetString());
            Assert.Equal(controller, result.GetProperty("controllerName").GetString());
            Assert.Equal($"/{area}/Search{(action == "Index" ? "" : suffix)}",
                result.GetProperty("path").GetString());
        }
    }
}
