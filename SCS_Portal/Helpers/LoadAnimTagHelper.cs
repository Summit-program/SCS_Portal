using Microsoft.AspNetCore.Razor.TagHelpers;

namespace SCS_Portal.Helpers
{
    [HtmlTargetElement("button", Attributes = "load-anim")]
    public class LoadAnimTagHelper : TagHelper
    {
        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            output.Attributes.RemoveAll("load-anim");
            output.Attributes.Add("data-load-anim", "");

            var content = await output.GetChildContentAsync();
            output.Content.SetHtmlContent($"<span class=\"btn-text\">{content.GetContent()}</span>");
        }
    }
}
