using System.Net;
using System.Net.Http.Json;
using System.Security.Principal;
using System.Text.Json;
using Edubase.Services.Approvals;
using Edubase.Services.Approvals.Models;
using Edubase.Services.Domain;
using Edubase.Web.UI.Controllers.Api;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers.Api
{
    public class ApprovalsApiControllerTests
    {
        [Theory]
        [InlineData("approve", null)]
        [InlineData("reject", "Incorrect establishment details")]
        public async Task PostBindsJsonAndForwardsTheAction(string action, string reason)
        {
            var service = new Mock<IApprovalService>(MockBehavior.Strict);
            service.Setup(x => x.ActionAsync(It.Is<PendingChangeRequestAction>(model =>
                    model.Ids.SequenceEqual(new[] { 12, 34 }) && model.ActionSpecifier == action &&
                    model.RejectionReason == reason), It.IsAny<IPrincipal>()))
                .ReturnsAsync(new ApiResponse { Success = true });
            await using var app = await StartApplication(service.Object);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var token = await client.GetStringAsync("/token");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);

            using var response = await client.PostAsJsonAsync("/api/approvals/change-request",
                new { action, ids = new[] { 12, 34 }, rejectionReason = reason });

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
            service.VerifyAll();
            service.Verify(x => x.ActionAsync(It.IsAny<PendingChangeRequestAction>(), It.IsAny<IPrincipal>()), Times.Once);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData("RequestVerificationToken", false)]
        [InlineData("X-CSRF-TOKEN", true)]
        public async Task PostRejectsMissingWrongOrInvalidAntiforgeryTokens(string header, bool invalidToken)
        {
            var service = new Mock<IApprovalService>(MockBehavior.Strict);
            await using var app = await StartApplication(service.Object);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var token = await client.GetStringAsync("/token");
            if (header != null)
            {
                client.DefaultRequestHeaders.Add(header, invalidToken ? "invalid-token" : token);
            }

            using var response = await client.PostAsJsonAsync("/api/approvals/change-request",
                new { action = "approve", ids = new[] { 12, 34 } });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            service.Verify(x => x.ActionAsync(It.IsAny<PendingChangeRequestAction>(), It.IsAny<IPrincipal>()), Times.Never);
        }

        [Theory]
        [InlineData("approve", null)]
        [InlineData("reject", "Incorrect establishment details")]
        public void BothSerializersPreserveTheActionContract(string action, string reason)
        {
            var json = JsonSerializer.Serialize(new { action, ids = new[] { 12, 34 }, rejectionReason = reason });
            var model = JsonSerializer.Deserialize<PendingChangeRequestAction>(json,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

            Assert.Equal(action, model.ActionSpecifier);
            Assert.Equal(new[] { 12, 34 }, model.Ids);
            Assert.Equal(reason, model.RejectionReason);

            foreach (var serialized in new[] { JsonSerializer.Serialize(model), Newtonsoft.Json.JsonConvert.SerializeObject(model) })
            {
                using var document = JsonDocument.Parse(serialized);
                Assert.Equal(action, document.RootElement.GetProperty("action").GetString());
                Assert.False(document.RootElement.TryGetProperty("Action", out _));
                Assert.False(document.RootElement.TryGetProperty("ActionSpecifier", out _));
                Assert.Equal(new[] { 12, 34 }, document.RootElement.GetProperty("Ids").EnumerateArray().Select(x => x.GetInt32()));
                Assert.Equal(reason, document.RootElement.GetProperty("RejectionReason").GetString());
            }
        }

        private static async Task<WebApplication> StartApplication(IApprovalService service)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton(service);
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(ApprovalsApiController).Assembly);
            builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
            var app = builder.Build();
            app.MapGet("/token", (HttpContext context, IAntiforgery antiforgery) =>
                antiforgery.GetAndStoreTokens(context).RequestToken);
            app.MapControllers();
            await app.StartAsync();
            return app;
        }
    }
}
