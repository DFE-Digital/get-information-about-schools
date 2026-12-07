using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Edubase.Web.UI.Helpers
{
    public static class FeatureHtmlExtensions
    {
        public static bool FeatureEnabled(this IHtmlHelper html, string feature)
            => html.ViewContext.HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>(feature);
    }
}
