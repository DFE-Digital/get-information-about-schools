using Edubase.Data.Entity;
using Edubase.Data.Repositories;
using Edubase.Web.UI.App_Start;
using Edubase.Web.UI.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.Helpers
{
    public class RazorViewRenderingTests
    {
        [Theory]
        [InlineData("Establishments", "EstablishmentsSearch", "Establishments/Search", "Index")]
        [InlineData("Groups", "GroupSearch", "Groups/Search/{action=index}", "GroupResults")]
        [InlineData("Governors", "GovernorSearch", "Governors/Search/{action=index}", "Index")]
        public async Task AreaSearchActionsResolveCompiledViewsUsingDiscoveredMetadata(string area, string controller, string route, string view)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(HomeController).Assembly.FullName,
                ContentRootPath = FindWebUiRoot(),
                EnvironmentName = "Development"
            });
            builder.Logging.ClearProviders();
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddWebUiFoundationServices(builder.Configuration);
            await using var app = builder.Build();
            using var scope = app.Services.CreateScope();
            var descriptors = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.IActionDescriptorCollectionProvider>()
                .ActionDescriptors.Items.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>().ToArray();
            foreach (var descriptor in descriptors.Where(x => x.ControllerTypeInfo.Namespace.Contains(".Areas.")))
            {
                var expectedArea = descriptor.ControllerTypeInfo.Namespace.Split(".Areas.")[1].Split('.')[0];
                Assert.Equal(expectedArea, descriptor.RouteValues["area"]);
            }
            var home = Assert.Single(descriptors.Where(x => x.ControllerTypeInfo.AsType() == typeof(HomeController) && x.ActionName == "About"));
            Assert.True(!home.RouteValues.TryGetValue("area", out var homeArea) || string.IsNullOrEmpty(homeArea));
            var action = Assert.Single(descriptors.Where(x => x.ControllerName == controller && x.ActionName == "Index"));
            Assert.Equal(area, action.RouteValues["area"]);
            Assert.Equal(route, action.AttributeRouteInfo.Template.TrimEnd('/'));
            var routes = new RouteData();
            foreach (var value in action.RouteValues) routes.Values[value.Key] = value.Value;
            var context = new ActionContext(new DefaultHttpContext { RequestServices = scope.ServiceProvider }, routes, action);

            var result = scope.ServiceProvider.GetRequiredService<ICompositeViewEngine>().FindView(context, view, isMainPage: true);

            Assert.True(result.Success, string.Join(Environment.NewLine, result.SearchedLocations ?? Array.Empty<string>()));
            Assert.Equal($"/Areas/{area}/Views/{controller}/{view}.cshtml", result.View.Path);
        }

        [Fact]
        public async Task AreaViewsFallBackToRootControllerViewsBeforeSharedViews()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(HomeController).Assembly.FullName,
                ContentRootPath = FindWebUiRoot(),
                EnvironmentName = "Development"
            });
            builder.Logging.ClearProviders();
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddWebUiFoundationServices(builder.Configuration);
            await using var app = builder.Build();
            using var scope = app.Services.CreateScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            var routes = new RouteData();
            routes.Values["area"] = "Groups";
            routes.Values["controller"] = "Home";
            routes.Values["action"] = "About";
            var actionContext = new ActionContext(http, routes, new ActionDescriptor());
            var options = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Mvc.Razor.RazorViewEngineOptions>>().Value;

            Assert.Equal(new[]
            {
                "/Areas/{2}/Views/{1}/{0}.cshtml",
                "/Areas/{2}/Views/Shared/{0}.cshtml",
                "/Views/{1}/{0}.cshtml",
                "/Views/Shared/{0}.cshtml"
            }, options.AreaViewLocationFormats);
            var result = scope.ServiceProvider.GetRequiredService<ICompositeViewEngine>().FindView(actionContext, "About", isMainPage: true);
            Assert.True(result.Success, string.Join(Environment.NewLine, result.SearchedLocations ?? Array.Empty<string>()));
            Assert.Equal("/Views/Home/About.cshtml", result.View.Path);
        }

        [Theory]
        [InlineData("Home", true)]
        [InlineData("Notifications", false)]
        public async Task AboutRendersCompiledLayoutsAssetsAndExpectedNotificationBanners(string controller, bool expectBanner)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(HomeController).Assembly.FullName,
                ContentRootPath = FindWebUiRoot(),
                WebRootPath = "public",
                EnvironmentName = "Development"
            });
            builder.Logging.ClearProviders();
            builder.Services.AddControllersWithViews();
            var repository = new Mock<INotificationBannerRepository>(MockBehavior.Strict);
            if (expectBanner)
            {
                repository.Setup(x => x.GetNotificationBanners(2)).Returns(new[]
                {
                    new NotificationBanner { RowKey = "test-banner", Content = "Migration banner rendering test" }
                });
            }
            builder.Services.AddSingleton(repository.Object);

            await using var app = builder.Build();
            app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
            using var scope = app.Services.CreateScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("localhost", 57188);
            http.Request.Path = "/about";
            http.Items["ScriptNonce"] = "render-test-nonce";
            http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(), "render-test"));
            var routeData = new RouteData();
            routeData.Values["controller"] = controller;
            routeData.Values["action"] = "About";
            var actionContext = new ActionContext(http, routeData, new ActionDescriptor());
            var engine = scope.ServiceProvider.GetRequiredService<ICompositeViewEngine>();

            var result = engine.GetView(null, "~/Views/Home/About.cshtml", isMainPage: true);

            Assert.True(result.Success, string.Join(Environment.NewLine, result.SearchedLocations ?? Array.Empty<string>()));
            using var writer = new StringWriter();
            var viewContext = new ViewContext(actionContext, result.View,
                new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
                new TempDataDictionary(http, scope.ServiceProvider.GetRequiredService<ITempDataProvider>()),
                writer, new HtmlHelperOptions());
            await result.View.RenderAsync(viewContext);

            var html = writer.ToString();
            Assert.Contains("<!doctype html>", html);
            Assert.Contains("<main id=\"main-content\"", html);
            Assert.Contains("govuk-service-navigation", html);
            Assert.Contains("/public/assets/stylesheets/main.css", html);
            Assert.Contains("/public/assets/scripts/build/bundle.", html);
            Assert.Contains("Back to top", html);
            Assert.Contains("nonce=\"render-test-nonce\"", html);
            Assert.Equal(expectBanner, html.Contains("Migration banner rendering test", StringComparison.Ordinal));
            repository.Verify(x => x.GetNotificationBanners(2), expectBanner ? Times.Once() : Times.Never());
        }

        private static string FindWebUiRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "Edubase.Web.UI");
                if (File.Exists(Path.Combine(candidate, "Edubase.Web.UI.csproj")))
                {
                    return candidate;
                }
            }

            throw new DirectoryNotFoundException("Cannot locate the Web.UI content root for Razor rendering tests.");
        }
    }
}
