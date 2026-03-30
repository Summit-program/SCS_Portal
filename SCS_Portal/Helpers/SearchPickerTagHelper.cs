using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text;

namespace SCS_Portal.Helpers
{
    [HtmlTargetElement("search-picker")]
    public class SearchPickerTagHelper : TagHelper
    {
        private const string ScriptEmittedKey = "SearchPickerScriptEmitted";

        private const string Script = """
            <script>
            (function () {
                const s = document.createElement('style');
                s.textContent = '.search-picker { position: relative; } .search-picker-group-label { font-size:0.75rem; font-weight:600; color:#6c757d; padding:6px 12px 2px; pointer-events:none; }';
                document.head.appendChild(s);

                function syncGroups(dropdown) {
                    dropdown.querySelectorAll('.search-picker-group-label').forEach(label => {
                        const g = label.dataset.group;
                        const hasVisible = [...dropdown.querySelectorAll(`button[data-group="${g}"]`)]
                            .some(b => b.style.display !== 'none');
                        label.style.display = hasVisible ? '' : 'none';
                    });
                }

                function initPickers(root) {
                    (root || document).querySelectorAll('.search-picker:not([data-sp])').forEach(picker => {
                        picker.dataset.sp = '1';
                        const search   = picker.querySelector('input[type="text"]');
                        const hidden   = picker.querySelector('input[type="hidden"]');
                        const dropdown = picker.querySelector('.search-picker-dropdown');
                        const btns     = [...dropdown.querySelectorAll('button[data-value]')];

                        if (hidden.value) {
                            const match = dropdown.querySelector(`button[data-value="${hidden.value}"]`);
                            if (match) search.value = match.textContent.trim();
                        }

                        search.addEventListener('focus', () => {
                            btns.forEach(b => b.style.display = '');
                            dropdown.querySelectorAll('.search-picker-group-label').forEach(l => l.style.display = '');
                            dropdown.style.display = 'block';
                        });

                        search.addEventListener('input', () => {
                            const q = search.value.toLowerCase();
                            btns.forEach(b => {
                                const labelMatch = b.textContent.toLowerCase().includes(q);
                                const groupMatch = (b.dataset.group || '').toLowerCase().includes(q);
                                b.style.display = (labelMatch || groupMatch) ? '' : 'none';
                            });
                            syncGroups(dropdown);
                            dropdown.style.display = 'block';
                        });

                        btns.forEach(btn => {
                            btn.addEventListener('click', () => {
                                hidden.value = btn.dataset.value;
                                search.value = btn.dataset.value ? btn.textContent.trim() : '';
                                dropdown.style.display = 'none';
                                hidden.dispatchEvent(new Event('change', { bubbles: true }));
                            });
                        });
                    });
                }

                document.addEventListener('click', e => {
                    if (!e.target.closest('.search-picker'))
                        document.querySelectorAll('.search-picker-dropdown').forEach(d => d.style.display = 'none');
                });

                window.SearchPicker = {
                    init: initPickers,
                    setValue: function (id, value) {
                        const picker = document.getElementById(id);
                        if (!picker) return;
                        const hidden   = picker.querySelector('input[type="hidden"]');
                        const dropdown = picker.querySelector('.search-picker-dropdown');
                        const match    = value ? dropdown.querySelector(`button[data-value="${value}"]`) : null;
                        hidden.value   = value || '';
                        picker.querySelector('input[type="text"]').value = (match && value) ? match.textContent.trim() : '';
                    },
                    clear: function (id) { this.setValue(id, ''); }
                };

                document.addEventListener('DOMContentLoaded', () => initPickers());
            })();
            </script>
            """;

        [HtmlAttributeName("name")]
        public string Name { get; set; } = "";

        [HtmlAttributeName("id")]
        public string Id { get; set; } = "";

        [HtmlAttributeName("items")]
        public IEnumerable<SelectListItem> Items { get; set; } = Enumerable.Empty<SelectListItem>();

        [HtmlAttributeName("placeholder")]
        public string Placeholder { get; set; } = "Search...";

        [HtmlAttributeName("none-text")]
        public string NoneText { get; set; } = "— None —";

        [HtmlAttributeName("value")]
        public string Value { get; set; } = "";

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "div";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("class", "search-picker");
            output.Attributes.SetAttribute("id", Id);

            var sb = new StringBuilder();
            sb.AppendLine($@"<input type=""text"" class=""form-control"" placeholder=""{Placeholder}"" autocomplete=""off"">");
            sb.AppendLine($@"<input type=""hidden"" name=""{Name}"" value=""{Value}"">");
            sb.AppendLine(@"<div class=""search-picker-dropdown list-group shadow"" style=""display:none; position:absolute; z-index:1060; width:100%; max-height:200px; overflow-y:auto; background-color:#fff;"">");
            sb.AppendLine($@"    <button type=""button"" class=""list-group-item list-group-item-action small"" data-value="""">{NoneText}</button>");

            var grouped = Items.GroupBy(i => i.Group?.Name ?? "");
            foreach (var group in grouped)
            {
                if (!string.IsNullOrEmpty(group.Key))
                    sb.AppendLine($@"    <div class=""search-picker-group-label"" data-group=""{group.Key}"">{group.Key}</div>");
                foreach (var item in group)
                    sb.AppendLine($@"    <button type=""button"" class=""list-group-item list-group-item-action small ps-4"" data-value=""{item.Value}"" data-group=""{group.Key}"">{item.Text}</button>");
            }

            sb.AppendLine("</div>");

            // Emit the script once per page (first picker instance only)
            if (!context.Items.ContainsKey(ScriptEmittedKey))
            {
                context.Items[ScriptEmittedKey] = true;
                sb.AppendLine(Script);
            }

            output.Content.SetHtmlContent(sb.ToString());
        }
    }
}
