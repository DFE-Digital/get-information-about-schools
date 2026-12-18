using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Edubase.Services.Governors;
using Edubase.Web.UI.Areas.Governors.Controllers;
using Edubase.Web.UI.Areas.Governors.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers
{
    public class GovernorsBulkUpdateTests
    {
        [Theory]
        [InlineData("GET", "/Governors/BulkUpdate", "Index", "GovernorsBulkUpdate")]
        [InlineData("GET", "/Governors/BulkUpdate/Index", "Index", "GovernorsBulkUpdate")]
        [InlineData("POST", "/Governors/BulkUpdate/ProcessBulkUpdate", "ProcessBulkUpdate", "GovernorsProcessBulkUpdate")]
        [InlineData("GET", "/Governors/BulkUpdate/DownloadTemplate", "DownloadTemplate", null)]
        public async Task RoutesResolveAndGenerateWithoutExtraActionSegments(
            string method, string path, string action, string routeName)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddControllers().AddApplicationPart(typeof(GovernorsBulkUpdateController).Assembly);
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
                    Path = links.GetPathByAction(action, "GovernorsBulkUpdate", new { area = "Governors" }),
                    NamedPath = routeName == null ? null : links.GetPathByName(routeName, new { })
                });
            });
            app.MapControllers();
            await app.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            using var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(action, result.GetProperty("actionName").GetString());
            var expectedPath = action == "Index" ? "/Governors/BulkUpdate" : path;
            Assert.Equal(expectedPath, result.GetProperty("path").GetString());
            if (routeName != null)
            {
                Assert.Equal(expectedPath, result.GetProperty("namedPath").GetString());
            }
        }

        [Fact]
        public async Task EmptySubmissionRedisplaysUploadValidationWithoutCallingBackend()
        {
            var writeService = new Mock<IGovernorsWriteService>(MockBehavior.Strict);
            var readService = new Mock<IGovernorsReadService>(MockBehavior.Strict);
            var context = new DefaultHttpContext();
            using var controller = new GovernorsBulkUpdateController(writeService.Object, readService.Object)
            {
                ControllerContext = new ControllerContext { HttpContext = context },
                TempData = new TempDataDictionary(context, Mock.Of<ITempDataProvider>())
            };
            var model = new GovernorsBulkUpdateViewModel();

            var result = Assert.IsType<ViewResult>(await controller.ProcessBulkUpdate(model));

            Assert.Equal("Index", result.ViewName);
            Assert.Same(model, result.Model);
            Assert.Contains(controller.ModelState["BulkFile"].Errors,
                error => error.ErrorMessage == "Please upload a file.");
            Assert.Empty(controller.TempData);
            writeService.VerifyNoOtherCalls();
            readService.VerifyNoOtherCalls();
        }
    }
}
