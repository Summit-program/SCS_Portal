using Microsoft.AspNetCore.Razor.TagHelpers;

namespace SCS_Portal.Helpers
{
    [HtmlTargetElement("data-modal")]
    public class DataModal : TagHelper
    {
        [HtmlAttributeName("id")]
        public string Id { get; set; }

        [HtmlAttributeName("title")]
        public string Title { get; set; } = "Create New";

        [HtmlAttributeName("size")]
        public string Size { get; set; } = ""; // "", "modal-lg", "modal-xl", "modal-sm"

        [HtmlAttributeName("mode")]
        public string Mode { get; set; } = "create"; // "create" or "update"

        [HtmlAttributeName("save-button-text")]
        public string SaveButtonText { get; set; }

        [HtmlAttributeName("cancel-button-text")]
        public string CancelButtonText { get; set; } = "Cancel";

        [HtmlAttributeName("save-button-id")]
        public string SaveButtonId { get; set; }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            var childContent = await output.GetChildContentAsync();
            var innerContent = childContent.GetContent();

            output.TagName = "div";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("class", "modal fade");
            output.Attributes.SetAttribute("id", Id);
            output.Attributes.SetAttribute("tabindex", "-1");
            output.Attributes.SetAttribute("aria-labelledby", $"{Id}Label");
            output.Attributes.SetAttribute("aria-hidden", "true");

            var sizeClass = !string.IsNullOrEmpty(Size) ? $" {Size}" : "";
            var saveId = !string.IsNullOrEmpty(SaveButtonId) ? SaveButtonId : $"{Id}SaveBtn";

            // Auto-set button text based on mode if not explicitly provided
            var buttonText = SaveButtonText;
            if (string.IsNullOrEmpty(buttonText))
            {
                buttonText = Mode?.ToLower() == "update" ? "Update" : "Create";
            }

            var html = $@"
                <div class=""modal-dialog modal-dialog-centered{sizeClass}"">
                    <div class=""modal-content"">
                        <div class=""modal-header"">
                            <h5 class=""modal-title"" id=""{Id}Label"">{Title}</h5>
                            <button type=""button"" class=""btn-close"" data-bs-dismiss=""modal"" aria-label=""Close""></button>
                        </div>
                        <div class=""modal-body"">
                            {innerContent}
                        </div>
                        <div class=""modal-footer"">
                            <button type=""button"" class=""btn btn-secondary"" data-bs-dismiss=""modal"">{CancelButtonText}</button>
                            <button type=""button"" class=""btn btn-primary"" id=""{saveId}"" data-load-anim><span class=""btn-text"">{buttonText}</span></button>
                        </div>
                    </div>
                </div>";

            output.Content.SetHtmlContent(html);
        }
    }
}