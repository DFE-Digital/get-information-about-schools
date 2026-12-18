using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Edubase.Web.UI.Helpers.ModelBinding;
using Edubase.Web.UI.Models.Tools;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers
{
    public class IndependentSchoolsModelBindingTests
    {
        [Theory]
        [InlineData("", null, "g", null, true)]
        [InlineData("?a=search&Mode=w&d=101&d=202&MinDate.Day=1&MinDate.Month=12&MinDate.Year=2026", "search", "w", null, true)]
        [InlineData("?a=search&SelectedLocalAuthoritySetId=set-a", "search", "g", "set-a", true)]
        [InlineData("?a=search&MinDate.Day=32", "search", "g", null, false)]
        public async Task InitialNavigationAndSearchBindBeforeDropdownDataIsLoaded(
            string query, string action, string mode, string selectedSet, bool isValid)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddControllers(options =>
            {
                options.ValueProviderFactories.Insert(0, new BindAliasValueProviderFactory());
            }).AddApplicationPart(typeof(IndependentSchoolsBindingProbeController).Assembly);
            await using var app = builder.Build();
            app.UseDeveloperExceptionPage();
            app.MapControllers();
            await app.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            using var response = await client.GetAsync("/independent-schools-binding" + query);

            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(action, result.GetProperty("actionName").GetString());
            Assert.Equal(mode, result.GetProperty("mode").GetString());
            Assert.Equal(selectedSet, result.GetProperty("selectedLocalAuthoritySetId").GetString());
            Assert.Equal(isValid, result.GetProperty("isValid").GetBoolean());
            var option = Assert.Single(result.GetProperty("options").EnumerateArray());
            Assert.Equal("Test authority set", option.GetProperty("text").GetString());
            Assert.Equal("set-a", option.GetProperty("value").GetString());
            Assert.Equal(selectedSet == "set-a", option.GetProperty("selected").GetBoolean());
            if (mode == "w")
            {
                Assert.Equal(new[] { 101, 202 }, result.GetProperty("selectedLocalAuthorityIds")
                    .EnumerateArray().Select(x => x.GetInt32()).ToArray());
                Assert.Equal(new DateTime(2026, 12, 1), result.GetProperty("minDate").GetDateTime());
            }
        }
    }

    [Route("independent-schools-binding")]
    public class IndependentSchoolsBindingProbeController : ControllerBase
    {
        [HttpGet]
        public object Index(IndSchoolsSearchViewModel model)
        {
            model.LocalAuthoritySets = new[]
            {
                new IndSchoolsSearchViewModel.LASetViewModel
                {
                    Id = "set-a",
                    Name = "Test authority set",
                    LocalAuthorityIds = new[] { 101, 202 }
                }
            };

            return new
            {
                model.ActionName,
                model.Mode,
                model.SelectedLocalAuthoritySetId,
                model.SelectedLocalAuthorityIds,
                MinDate = model.MinDate.ToDateTime(),
                IsValid = ModelState.IsValid,
                Options = model.LocalAuthoritySetSelectList
            };
        }
    }
}
