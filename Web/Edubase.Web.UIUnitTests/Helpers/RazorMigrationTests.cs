using System.Reflection;
using Edubase.Data.Entity;
using Edubase.Data.Repositories;
using Edubase.Web.UI.Helpers;
using Edubase.Web.UI.Models.Notifications;
using Edubase.Web.UI.ViewComponents;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.Helpers
{
    public class RazorMigrationTests
    {
        [Fact]
        public void LegacyAssemblyInfoIncludesTheLocalUserSecretsIdentifier()
        {
            var attribute = typeof(Edubase.Web.UI.Controllers.HomeController).Assembly
                .GetCustomAttribute<Microsoft.Extensions.Configuration.UserSecrets.UserSecretsIdAttribute>();

            Assert.NotNull(attribute);
            Assert.Equal("Edubase.Web.UI-LocalDevelopment", attribute.UserSecretsId);
        }

        [Fact]
        public void FilterSkipLinkEncodesTheTargetWithoutEncodingTheLinkMarkup()
        {
            var result = ViewMarkupHelpers.FilterSkipLink("#results\" onclick=\"alert(1)").ToHtmlString();

            Assert.Equal("<a href=\"#results&quot; onclick=&quot;alert(1)\" class=\"govuk-visually-hidden-focusable gias-filter-skip-link\">Skip to results</a>", result);
        }

        [Fact]
        public void SharedMarkupPreservesAccessibleControlsAndSpinnerStructure()
        {
            Assert.Contains("href=\"#top\"", ViewMarkupHelpers.BackToTopLink().ToHtmlString());
            Assert.Contains("Back to top", ViewMarkupHelpers.BackToTopLink().ToHtmlString());
            Assert.Contains("focusable=\"false\"", ViewMarkupHelpers.MapButtonIcon().ToHtmlString());
            Assert.Contains("viewBox=\"0 0 20 20\"", ViewMarkupHelpers.BurgerButtonIcon().ToHtmlString());
            Assert.Contains("viewBox=\"0 0 30 30\"", ViewMarkupHelpers.FilterIcon().ToHtmlString());
            Assert.Equal("<span class=\"govuk-visually-hidden\">Opens a dialog</span>", ViewMarkupHelpers.DialogHiddenPrompt().ToHtmlString());
            Assert.Equal("<a href=\"#results-container\" class=\"govuk-visually-hidden-focusable gias-filter-skip-link\">Skip to results</a>", ViewMarkupHelpers.FilterSkipLink().ToHtmlString());
            Assert.Equal("<div id=\"loading-spinner\" class=\"lds-spinner\">" + string.Concat(Enumerable.Repeat("<div></div>", 12)) + "</div>", ViewMarkupHelpers.CssSpinner().ToHtmlString());
        }

        [Fact]
        public void ToHtmlStringUsesTheContentEncodingContract()
        {
            var content = new HtmlContentBuilder().Append("<script>").AppendHtml("<strong>safe</strong>");

            Assert.Equal("&lt;script&gt;<strong>safe</strong>", content.ToHtmlString());
        }

        [Fact]
        public void CollectionItemsReuseSubmittedIndicesAndRestoreThePreviousPrefix()
        {
            var context = new DefaultHttpContext();
            context.Request.ContentType = "application/x-www-form-urlencoded";
            context.Request.Form = new FormCollection(new Dictionary<string, StringValues>
            {
                ["Proprietors.index"] = new StringValues(new[] { "first", "second" })
            });
            using var writer = new StringWriter();
            var helper = CreateHelper(context, writer);
            helper.ViewData.TemplateInfo.HtmlFieldPrefix = "Parent";

            using (helper.BeginCollectionItem("Proprietors"))
            {
                Assert.Equal("Proprietors[first]", helper.ViewData.TemplateInfo.HtmlFieldPrefix);
                using (helper.BeginCollectionItem("Proprietors"))
                {
                    Assert.Equal("Proprietors[second]", helper.ViewData.TemplateInfo.HtmlFieldPrefix);
                }
                Assert.Equal("Proprietors[first]", helper.ViewData.TemplateInfo.HtmlFieldPrefix);
            }

            Assert.Equal("Parent", helper.ViewData.TemplateInfo.HtmlFieldPrefix);
            Assert.Equal("<input autocomplete=\"off\" name=\"Proprietors.index\" type=\"hidden\" value=\"first\" /><input autocomplete=\"off\" name=\"Proprietors.index\" type=\"hidden\" value=\"second\" />", writer.ToString());
        }

        [Fact]
        public void CollectionItemEncodesSubmittedIndexInTheHiddenInput()
        {
            var context = new DefaultHttpContext();
            context.Request.ContentType = "application/x-www-form-urlencoded";
            context.Request.Form = new FormCollection(new Dictionary<string, StringValues>
            {
                ["Items.index"] = "\"><script>alert(1)</script>"
            });
            using var writer = new StringWriter();
            var helper = CreateHelper(context, writer);

            using (helper.BeginCollectionItem("Items"))
            {
                Assert.Equal("Items[\"><script>alert(1)</script>]", helper.ViewData.TemplateInfo.HtmlFieldPrefix);
            }

            Assert.Contains("value=\"&quot;&gt;&lt;script&gt;alert(1)&lt;/script&gt;\"", writer.ToString());
            Assert.DoesNotContain("<script>", writer.ToString());
        }

        [Fact]
        public void NotificationComponentPreservesBannerLimitAndChronologicalOrdering()
        {
            var later = new NotificationBanner { RowKey = "later", Start = new DateTime(2026, 12, 2) };
            var earlier = new NotificationBanner { RowKey = "earlier", Start = new DateTime(2026, 12, 1) };
            var repository = new Mock<INotificationBannerRepository>(MockBehavior.Strict);
            repository.Setup(x => x.GetNotificationBanners(2)).Returns(new[] { later, earlier });

            var result = Assert.IsType<ViewViewComponentResult>(new NotificationBannersViewComponent(repository.Object).Invoke());

            Assert.Equal("~/Views/Shared/_NotificationsBannersPartial.cshtml", result.ViewName);
            var model = Assert.IsType<NotificationsBannersViewModel>(result.ViewData.Model);
            Assert.Equal(new[] { "earlier", "later" }, model.Banners.Select(x => x.RowKey));
            repository.Verify(x => x.GetNotificationBanners(2), Times.Once);
        }

        [Fact]
        public void WebpackAssetsResolveFromTheHostContentRoot()
        {
            var root = Path.Combine(Path.GetTempPath(), "gias-razor-assets-" + Guid.NewGuid().ToString("N"));
            var assets = Path.Combine(root, "public", "assets", "scripts", "build");
            Directory.CreateDirectory(assets);
            try
            {
                File.WriteAllText(Path.Combine(assets, "bundle.first.js"), string.Empty);
                var environment = new Mock<IWebHostEnvironment>();
                environment.SetupGet(x => x.ContentRootPath).Returns(root);
                using var services = new ServiceCollection().AddSingleton(environment.Object).BuildServiceProvider();
                var context = new DefaultHttpContext { RequestServices = services };
                using var writer = new StringWriter();
                var helper = CreateHelper(context, writer);

                Assert.Equal("/public/assets/scripts/build/bundle.first.js", helper.GetWebpackScriptUrl("bundle.*.js"));
                Assert.Throws<InvalidOperationException>(() => helper.GetWebpackScriptUrl("missing.*.js"));
                File.WriteAllText(Path.Combine(assets, "bundle.second.js"), string.Empty);
                Assert.Throws<InvalidOperationException>(() => helper.GetWebpackScriptUrl("bundle.*.js"));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        private static IHtmlHelper CreateHelper(HttpContext context, TextWriter writer)
        {
            var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary());
            var helper = new Mock<IHtmlHelper>(MockBehavior.Strict);
            helper.SetupGet(x => x.ViewData).Returns(viewData);
            helper.SetupGet(x => x.ViewContext).Returns(new ViewContext { HttpContext = context, ViewData = viewData, Writer = writer });
            return helper.Object;
        }
    }
}
