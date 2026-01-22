using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text;

namespace SCS_Portal.Helpers
{
    /// <summary>
    /// Server-side DataTable - for Transaction data (bookings)
    /// Controller fetches paginated data, pagination triggers page reload with query params
    ///
    /// Usage:
    /// <datatable-server id="pendingTable"
    ///                   page="@ViewBag.PendingPage"
    ///                   page-size="@ViewBag.PendingPageSize"
    ///                   total-count="@ViewBag.TotalPending"
    ///                   page-param="pendingPage"
    ///                   page-size-param="pendingPageSize">
    /// </datatable-server>
    /// </summary>
    [HtmlTargetElement("datatable-server")]
    public class DataTableServerTagHelper : TagHelper
    {
        [HtmlAttributeName("id")]
        public string Id { get; set; } = "dataTable";

        [HtmlAttributeName("page")]
        public int Page { get; set; } = 1;

        [HtmlAttributeName("page-size")]
        public int PageSize { get; set; } = 10;

        [HtmlAttributeName("total-count")]
        public int TotalCount { get; set; } = 0;

        [HtmlAttributeName("page-param")]
        public string PageParam { get; set; } = "page";

        [HtmlAttributeName("page-size-param")]
        public string PageSizeParam { get; set; } = "pageSize";

        [HtmlAttributeName("enable-card-view")]
        public bool EnableCardView { get; set; } = true;

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            context.Items["TableId"] = Id;
            context.Items["EnableCardView"] = EnableCardView;

            var childContent = await output.GetChildContentAsync();
            var innerContent = childContent.GetContent();

            output.TagName = "div";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("class", "datatable-wrapper");

            var totalPages = (int)Math.Ceiling((double)TotalCount / PageSize);
            var startRecord = TotalCount > 0 ? (Page - 1) * PageSize + 1 : 0;
            var endRecord = Math.Min(Page * PageSize, TotalCount);

            var html = new StringBuilder();

            // Table view (desktop)
            html.AppendLine($@"<div class=""table-view"">");
            html.AppendLine(@"<div class=""table-responsive"">");
            html.AppendLine($@"<table class=""table table-striped table-hover align-middle mb-0 small"" id=""{Id}"">");
            html.AppendLine(innerContent);
            html.AppendLine("</table></div></div>");

            // Card view (mobile)
            if (EnableCardView)
            {
                html.AppendLine($@"<div class=""card-view"" id=""{Id}-cards""></div>");
            }

            // Pagination controls
            html.AppendLine($@"
                <div class=""d-flex justify-content-between align-items-center mt-3"">
                    <div class=""d-flex align-items-center gap-2"">
                        <div class=""text-muted small"">
                            {(TotalCount > 0 ? $"Showing {startRecord}-{endRecord} of {TotalCount}" : "No records found")}
                        </div>
                        <div class=""d-flex align-items-center gap-1 ms-3"">
                            <span class=""text-muted small"">Show:</span>
                            <select id=""{Id}-pageSize"" class=""form-select form-select-sm"" style=""width: auto;"" onchange=""window.{Id}_changePageSize(this.value)"">
                                <option value=""5"" {(PageSize == 5 ? "selected" : "")}>5</option>
                                <option value=""10"" {(PageSize == 10 ? "selected" : "")}>10</option>
                                <option value=""25"" {(PageSize == 25 ? "selected" : "")}>25</option>
                                <option value=""50"" {(PageSize == 50 ? "selected" : "")}>50</option>
                                <option value=""100"" {(PageSize == 100 ? "selected" : "")}>100</option>
                            </select>
                        </div>
                    </div>
                    <nav>
                        <ul class=""pagination mb-0"">
                            {GeneratePaginationHtml(Page, totalPages)}
                        </ul>
                    </nav>
                </div>");

            // JavaScript for page navigation
            html.AppendLine(GenerateServerSideJS());
            html.AppendLine(GenerateCSS(context));

            output.Content.SetHtmlContent(html.ToString());
        }

        private string GeneratePaginationHtml(int currentPage, int totalPages)
        {
            if (totalPages <= 1) return "";

            var sb = new StringBuilder();

            // Previous button
            sb.Append($@"<li class=""page-item {(currentPage <= 1 ? "disabled" : "")}"">
                <button class=""page-link"" onclick=""window.{Id}_goToPage({currentPage - 1})"">&lt;</button>
            </li>");

            // Page numbers
            if (totalPages <= 5)
            {
                for (int i = 1; i <= totalPages; i++)
                {
                    sb.Append($@"<li class=""page-item {(i == currentPage ? "active" : "")}"">
                        <button class=""page-link"" onclick=""window.{Id}_goToPage({i})"">{i}</button>
                    </li>");
                }
            }
            else
            {
                // Always show first page
                sb.Append($@"<li class=""page-item {(currentPage == 1 ? "active" : "")}"">
                    <button class=""page-link"" onclick=""window.{Id}_goToPage(1)"">1</button>
                </li>");

                if (currentPage > 3)
                {
                    sb.Append(@"<li class=""page-item disabled""><span class=""page-link"">...</span></li>");
                }

                // Middle pages
                int startPage = Math.Max(2, currentPage - 1);
                int endPage = Math.Min(totalPages - 1, currentPage + 1);

                for (int i = startPage; i <= endPage; i++)
                {
                    sb.Append($@"<li class=""page-item {(i == currentPage ? "active" : "")}"">
                        <button class=""page-link"" onclick=""window.{Id}_goToPage({i})"">{i}</button>
                    </li>");
                }

                if (currentPage < totalPages - 2)
                {
                    sb.Append(@"<li class=""page-item disabled""><span class=""page-link"">...</span></li>");
                }

                // Always show last page
                sb.Append($@"<li class=""page-item {(currentPage == totalPages ? "active" : "")}"">
                    <button class=""page-link"" onclick=""window.{Id}_goToPage({totalPages})"">{totalPages}</button>
                </li>");
            }

            // Next button
            sb.Append($@"<li class=""page-item {(currentPage >= totalPages ? "disabled" : "")}"">
                <button class=""page-link"" onclick=""window.{Id}_goToPage({currentPage + 1})"">&gt;</button>
            </li>");

            return sb.ToString();
        }

        private string GenerateServerSideJS()
        {
            return $@"
<script>
(function() {{
    var tableId = '{Id}';
    var pageParam = '{PageParam}';
    var pageSizeParam = '{PageSizeParam}';
    var headerTexts = [];

    function init() {{
        var table = document.getElementById(tableId);
        if (!table) return;

        // Collect header texts for card view
        var headers = table.querySelectorAll('thead th');
        headers.forEach(function(th) {{
            headerTexts.push(th.textContent.trim().replace(/[▲▼]/g, '').trim());
        }});

        // Render card view
        renderCards();

        // Search functionality (client-side filtering of current page)
        var searchInput = document.getElementById(tableId + '-search');
        if (searchInput) {{
            searchInput.addEventListener('input', function() {{
                var searchTerm = this.value.toLowerCase();
                var tbody = document.getElementById(tableId + 'Body');
                if (!tbody) return;
                var rows = tbody.querySelectorAll('tr');
                rows.forEach(function(row) {{
                    row.style.display = row.innerText.toLowerCase().includes(searchTerm) ? '' : 'none';
                }});
            }});
        }}
    }}

    function renderCards() {{
        var container = document.getElementById(tableId + '-cards');
        if (!container) return;

        var tbody = document.getElementById(tableId + 'Body');
        if (!tbody) return;

        container.innerHTML = '';
        var rows = tbody.querySelectorAll('tr');

        rows.forEach(function(row) {{
            var cells = Array.from(row.cells);
            var card = document.createElement('div');
            card.className = 'data-card';
            var cardContent = '';
            cells.forEach(function(cell, index) {{
                if (headerTexts[index]) {{
                    cardContent += '<div class=""card-row"">';
                    cardContent += '<div class=""card-label"">' + headerTexts[index] + '</div>';
                    cardContent += '<div class=""card-value"">' + cell.innerHTML + '</div>';
                    cardContent += '</div>';
                }}
            }});
            card.innerHTML = cardContent;
            container.appendChild(card);
        }});
    }}

    // Go to specific page
    window.{Id}_goToPage = function(page) {{
        var url = new URL(window.location.href);
        url.searchParams.set(pageParam, page);
        window.location.href = url.toString();
    }};

    // Change page size
    window.{Id}_changePageSize = function(size) {{
        var url = new URL(window.location.href);
        url.searchParams.set(pageSizeParam, size);
        url.searchParams.set(pageParam, '1'); // Reset to page 1
        window.location.href = url.toString();
    }};

    if (document.readyState === 'loading') {{
        document.addEventListener('DOMContentLoaded', init);
    }} else {{
        init();
    }}
}})();
</script>";
        }

        private string GenerateCSS(TagHelperContext context)
        {
            var globalCss = "";
            if (!context.Items.ContainsKey("DataTableCssAdded"))
            {
                context.Items["DataTableCssAdded"] = true;
                globalCss = @"
<style id='datatable-global-css'>
.card-view { display: none; }
.data-card { background: #fff; border: 1px solid #dee2e6; border-radius: 8px; padding: 1rem; margin-bottom: 1rem; box-shadow: 0 2px 4px rgba(0,0,0,0.05); }
.data-card:hover { box-shadow: 0 4px 8px rgba(0,0,0,0.1); }
.card-row { display: flex; justify-content: space-between; align-items: center; padding: 0.5rem 0; border-bottom: 1px solid #f0f0f0; }
.card-row:last-child { border-bottom: none; }
.card-label { font-weight: 600; font-size: 0.875rem; color: #495057; flex: 0 0 40%; }
.card-value { font-size: 0.875rem; color: #212529; flex: 1; text-align: right; }
@media (max-width: 768px) {
    .datatable-wrapper > .table-view { display: none !important; }
    .datatable-wrapper > .card-view { display: block !important; }
}
@media (min-width: 769px) {
    .datatable-wrapper > .table-view { display: block !important; }
    .datatable-wrapper > .card-view { display: none !important; }
}
.fs06 { font-size: 0.6rem; }
.text-body-tertiary { color: #adb5bd !important; }
</style>";
            }

            return $@"
{globalCss}
<style>
#{Id} th, #{Id} td {{ vertical-align: middle; text-align: center; white-space: normal; word-break: break-word; }}
#{Id} thead th {{ background-color: #f8f9fa; font-weight: 600; font-size: 0.9rem; white-space: nowrap; }}
#{Id} tbody td {{ font-size: 0.875rem; }}
#{Id} tbody tr:hover {{ background-color: #f1f3f5; }}
</style>";
        }
    }
}
