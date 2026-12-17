using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Edubase.Web.UI.Areas.Establishments.Models.Search;
using Edubase.Web.UI.Areas.Governors.Models;
using Edubase.Web.UI.Areas.Groups.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers
{
    public class DownloadModelBindingTests
    {
        [Theory]
        [InlineData("establishments")]
        [InlineData("groups")]
        [InlineData("governors")]
        public async Task DownloadSetupBindsWithoutReadingUnavailableProgress(string category)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddControllers().AddApplicationPart(typeof(DownloadBindingProbeController).Assembly);
            await using var app = builder.Build();
            app.UseDeveloperExceptionPage();
            app.MapControllers();
            await app.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            using var response = await client.GetAsync($"/download-binding/{category}?SearchQueryString=tok%3Dtest&FileFormat=0");

            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("tok=test", result.GetProperty("searchQueryString").GetString());
            Assert.Equal(0, result.GetProperty("fileFormat").GetInt32());
            Assert.True(result.GetProperty("isValid").GetBoolean());
        }
    }

    [Route("download-binding")]
    public class DownloadBindingProbeController : ControllerBase
    {
        [HttpGet("establishments")]
        public object Establishments(EstablishmentSearchDownloadViewModel model) =>
            new { model.SearchQueryString, model.FileFormat, IsValid = ModelState.IsValid };

        [HttpGet("groups")]
        public object Groups(GroupSearchDownloadViewModel model) =>
            new { model.SearchQueryString, model.FileFormat, IsValid = ModelState.IsValid };

        [HttpGet("governors")]
        public object Governors(GovernorSearchDownloadViewModel model) =>
            new { model.SearchQueryString, model.FileFormat, IsValid = ModelState.IsValid };
    }
}
