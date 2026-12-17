using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Edubase.Data.Entity;
using Edubase.Data.Repositories;
using Edubase.Web.UI.Areas.Establishments.Controllers;
using Edubase.Web.UI.Helpers.ModelBinding;
using Edubase.Web.UI.Helpers.ValueProviders;
using Edubase.Web.UI.Controllers.Api;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers.Api
{
    public class SearchApiControllerTests
    {
        [Theory]
        [InlineData("SelectedEstablishmentTypeIds", "22", "27")]
        [InlineData("SelectedEstablishmentStatusIds", "1", "4")]
        [InlineData("RadiusInMiles", "5", null)]
        [InlineData("SortBy", "a", null)]
        public async Task TokenFiltersResolveTheirModelBindingAliases(string property, string first, string second)
        {
            var provider = await CreateTokenValueProvider("?tok=test-token");

            var result = provider.GetValue(property);

            Assert.Equal(second == null ? new[] { first } : new[] { first, second }, result.Values.ToArray());
        }

        [Theory]
        [InlineData("?tok=test-token&a=28&a=36", "SelectedEstablishmentTypeIds", "28", "36")]
        [InlineData("?tok=test-token&SelectedEstablishmentTypeIds=28&SelectedEstablishmentTypeIds=36", "SelectedEstablishmentTypeIds", "28", "36")]
        [InlineData("?tok=test-token&b=3&b=4", "SelectedEstablishmentStatusIds", "3", "4")]
        public async Task ExplicitQueryFiltersTakePrecedenceOverTokenFilters(string query, string property, string first, string second)
        {
            var provider = await CreateTokenValueProvider(query);

            Assert.Equal(new[] { first, second }, provider.GetValue(property).Values.ToArray());
        }

        private static async Task<CompositeValueProvider> CreateTokenValueProvider(string query)
        {
            var repository = new Mock<ITokenRepository>(MockBehavior.Strict);
            repository.Setup(x => x.Get("test-token")).Returns(new Token("SearchType=EstablishmentAll&a=22&a=27&b=1&b=4&aa=5&z=a"));
            using var services = new ServiceCollection().AddSingleton(repository.Object).BuildServiceProvider();
            var httpContext = new DefaultHttpContext { RequestServices = services };
            httpContext.Request.QueryString = new QueryString(query);
            var actionContext = new ActionContext
            {
                HttpContext = httpContext,
                ActionDescriptor = new ControllerActionDescriptor
                {
                    MethodInfo = typeof(EstablishmentsSearchController).GetMethod(nameof(EstablishmentsSearchController.ResultsPartial))
                }
            };
            var context = new ValueProviderFactoryContext(actionContext);
            await new BindAliasValueProviderFactory().CreateValueProviderAsync(context);
            await new QueryStringValueProviderFactory().CreateValueProviderAsync(context);
            await new TokenValueProviderFactory().CreateValueProviderAsync(context);
            return new CompositeValueProvider(context.ValueProviders);
        }

        [Theory]
        [InlineData("SearchType=Text&TextSearchModel.Text=school&b=1&b=3&a=1")]
        [InlineData("SearchType=Location&LocationSearchModel.Text=Camden%2C%20London&LocationSearchModel.AutoSuggestValue=51.539%2C%20-0.142&aa=5")]
        public async Task TokenizePreservesFiltersAndReturnsTheStoredTokenId(string filters)
        {
            Token storedToken = null;
            var repository = new Mock<ITokenRepository>(MockBehavior.Strict);
            repository.Setup(x => x.CreateAsync(It.IsAny<Token>()))
                .Callback<Token>(token => storedToken = token)
                .Returns(Task.CompletedTask);
            await using var app = await StartApplication(repository.Object);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var csrfToken = await client.GetStringAsync("/csrf-token");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfToken);
            using var content = new StringContent(filters, Encoding.UTF8, "application/x-www-form-urlencoded");

            using var response = await client.PostAsync("/api/tokenize", content);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(storedToken);
            Assert.Equal(filters, storedToken.Data);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(storedToken.Id, result.GetProperty("token").GetString());
            repository.Verify(x => x.CreateAsync(It.IsAny<Token>()), Times.Once);
        }

        [Theory]
        [InlineData(null, false, true)]
        [InlineData("RequestVerificationToken", false, true)]
        [InlineData("X-CSRF-TOKEN", true, true)]
        [InlineData("X-CSRF-TOKEN", false, false)]
        public async Task TokenizeRejectsInvalidAntiforgeryWithoutStoringFilters(string header, bool invalidToken, bool includeCookie)
        {
            var repository = new Mock<ITokenRepository>(MockBehavior.Strict);
            await using var app = await StartApplication(repository.Object);
            using var handler = new HttpClientHandler { UseCookies = includeCookie };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(app.Urls.Single()) };
            var csrfToken = await client.GetStringAsync("/csrf-token");
            if (header != null)
            {
                client.DefaultRequestHeaders.Add(header, invalidToken ? "invalid-token" : csrfToken);
            }
            using var content = new StringContent("SearchType=Text&b=1", Encoding.UTF8, "application/x-www-form-urlencoded");

            using var response = await client.PostAsync("/api/tokenize", content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            repository.Verify(x => x.CreateAsync(It.IsAny<Token>()), Times.Never);
        }

        private static async Task<WebApplication> StartApplication(ITokenRepository repository)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton(repository);
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(SearchApiController).Assembly);
            builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
            var app = builder.Build();
            app.MapGet("/csrf-token", (HttpContext context, IAntiforgery antiforgery) =>
                antiforgery.GetAndStoreTokens(context).RequestToken);
            app.MapControllers();
            await app.StartAsync();
            return app;
        }
    }
}
