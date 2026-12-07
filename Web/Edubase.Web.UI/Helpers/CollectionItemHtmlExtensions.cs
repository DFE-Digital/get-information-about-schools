using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Edubase.Web.UI.Helpers
{
    public static class CollectionItemHtmlExtensions
    {
        public static IDisposable BeginCollectionItem(this IHtmlHelper html, string collectionName)
        {
            ArgumentNullException.ThrowIfNull(html);
            ArgumentException.ThrowIfNullOrEmpty(collectionName);

            var indexName = collectionName + ".index";
            var context = html.ViewContext.HttpContext;
            var cacheKey = (typeof(CollectionItemHtmlExtensions), indexName);
            if (!context.Items.TryGetValue(cacheKey, out var cachedIndices))
            {
                var indices = context.Request.HasFormContentType
                    ? context.Request.Form[indexName].Where(x => !string.IsNullOrEmpty(x))
                    : Enumerable.Empty<string>();
                cachedIndices = new Queue<string>(indices);
                context.Items[cacheKey] = cachedIndices;
            }

            var submittedIndices = (Queue<string>)cachedIndices;
            var index = submittedIndices.Count > 0 ? submittedIndices.Dequeue() : Guid.NewGuid().ToString();
            var input = new TagBuilder("input") { TagRenderMode = TagRenderMode.SelfClosing };
            input.Attributes["type"] = "hidden";
            input.Attributes["name"] = indexName;
            input.Attributes["value"] = index;
            input.Attributes["autocomplete"] = "off";
            input.WriteTo(html.ViewContext.Writer, HtmlEncoder.Default);

            return new CollectionItemPrefixScope(html.ViewData.TemplateInfo, collectionName + "[" + index + "]");
        }

        private sealed class CollectionItemPrefixScope : IDisposable
        {
            private readonly TemplateInfo _templateInfo;
            private readonly string _previousPrefix;

            public CollectionItemPrefixScope(TemplateInfo templateInfo, string prefix)
            {
                _templateInfo = templateInfo;
                _previousPrefix = templateInfo.HtmlFieldPrefix;
                templateInfo.HtmlFieldPrefix = prefix;
            }

            public void Dispose()
            {
                _templateInfo.HtmlFieldPrefix = _previousPrefix;
            }
        }
    }
}
