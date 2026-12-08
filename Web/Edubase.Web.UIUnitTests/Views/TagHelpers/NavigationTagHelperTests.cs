using System.Collections.Generic;
using System.Threading.Tasks;
using Edubase.Web.UI.Views.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Xunit;

namespace Edubase.Web.UIUnitTests.Views.TagHelpers
{
    public class NavigationTagHelperTests
    {
        [Fact]
        public void BackToTopLink_HasAnEndTag()
        {
            var output = CreateOutput("back-to-top-link");

            new BackToTopLinkTagHelper().Process(CreateContext(), output);

            Assert.Equal("a", output.TagName);
            Assert.Equal(TagMode.StartTagAndEndTag, output.TagMode);
            Assert.Contains("Back to top", output.Content.GetContent());
        }

        [Fact]
        public void FilterIcon_HasAnEndTag()
        {
            var output = CreateOutput("filter-icon");

            new FilterIconTagHelper().Process(CreateContext(), output);

            Assert.Equal("svg", output.TagName);
            Assert.Equal(TagMode.StartTagAndEndTag, output.TagMode);
        }

        private static TagHelperContext CreateContext()
        {
            return new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "test");
        }

        private static TagHelperOutput CreateOutput(string tagName)
        {
            return new TagHelperOutput(tagName, new TagHelperAttributeList(),
                (useCachedResult, encoder) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()))
            {
                TagMode = TagMode.SelfClosing
            };
        }
    }
}
