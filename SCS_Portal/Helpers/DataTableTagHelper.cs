using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text;

namespace SCS_Portal.Helpers
{
    [HtmlTargetElement("datatable")]
    public class DataTableTagHelper : TagHelper
    {
        [HtmlAttributeName("id")]
        public string Id { get; set; }

        [HtmlAttributeName("items-per-page")]
        public int ItemsPerPage { get; set; } = 5;

        [HtmlAttributeName("sort-direction")]
        public string SortDirection { get; set; } = "asc";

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

            var html = new StringBuilder();

            // Table view (desktop)
            html.AppendLine($@"<div class=""table-view"">");
            html.AppendLine(@"<div class=""table-responsive"">");
            html.AppendLine($@"<table class=""table table-striped table-hover align-middle mb-0 small"" id=""{Id}"">");
            html.AppendLine(innerContent);
            html.AppendLine("</table></div></div>");

            // Card view (mobile) - only if enabled
            if (EnableCardView)
            {
                html.AppendLine($@"<div class=""card-view"" id=""{Id}-cards""></div>");
            }

            html.AppendLine($@"
                <div class=""d-flex justify-content-between align-items-center mt-3"">
                    <div class=""d-flex align-items-center gap-2"">
                        <div id=""{Id}-paginationInfo"" class=""text-muted small""></div>
                        <div class=""d-flex align-items-center gap-1 ms-3"">
                            <span class=""text-muted small"">Show:</span>
                            <select id=""{Id}-itemsPerPage"" class=""form-select form-select-sm"" style=""width: auto;"">
                                <option value=""5"" {(ItemsPerPage == 5 ? "selected" : "")}>5</option>
                                <option value=""10"" {(ItemsPerPage == 10 ? "selected" : "")}>10</option>
                                <option value=""50"" {(ItemsPerPage == 50 ? "selected" : "")}>50</option>
                                <option value=""100"" {(ItemsPerPage == 100 ? "selected" : "")}>100</option>
                            </select>
                        </div>
                    </div>
                    <ul class=""pagination"" id=""{Id}-pagination""></ul>
                </div>");

            html.AppendLine(GenerateJavaScript(Id, ItemsPerPage, SortDirection));
            html.AppendLine(GenerateCSS(Id, context));

            output.Content.SetHtmlContent(html.ToString());
        }

        private string GenerateJavaScript(string tableId, int itemsPerPage, string sortDirection)
        {
            var bodyId = $"{tableId}Body";
            var defaultSortAsc = sortDirection.ToLower() == "asc" ? "true" : "false";

            return $@"
<script>
(function() {{
    var tableId = '{tableId}';
    var bodyId = '{bodyId}';
    var originalRows = null;
    var currentPage = 1;
    var itemsPerPage = {itemsPerPage};
    var sortedColumn = -1;
    var sortAsc = false;
    var defaultSortAsc = {defaultSortAsc};
    var headerTexts = [];

    function init() {{
        var tbody = document.getElementById(bodyId);
        if (!tbody) {{
            console.error('tbody not found:', bodyId);
            return;
        }}

        originalRows = Array.from(tbody.querySelectorAll('tr'));

        // Get header texts for card view
        var table = document.getElementById(tableId);
        var headers = table.querySelectorAll('thead th');
        headers.forEach(function(th) {{
            var text = th.textContent.trim();
            // Remove sort icons from text
            text = text.replace(/[▲▼]/g, '').trim();
            headerTexts.push(text);
        }});

        // Attach sort handlers dynamically based on actual DOM position
        var sortableHeaders = table.querySelectorAll('thead th[sortable=""true""]');

        sortableHeaders.forEach(function(th) {{
            var colIndex = Array.from(th.parentElement.children).indexOf(th);
            var sortTrigger = th.querySelector('.sort-trigger');

            if (sortTrigger) {{
                sortTrigger.onclick = function() {{
                    sortColumn(colIndex);
                }};
            }}
        }});

        if (sortableHeaders.length > 0) {{
            var firstSortableHeader = sortableHeaders[0];
            var firstSortableColIndex = Array.from(firstSortableHeader.parentElement.children).indexOf(firstSortableHeader);
            sortColumn(firstSortableColIndex);
        }} else {{
            paginate();
        }}

        var itemsPerPageSelect = document.getElementById(tableId + '-itemsPerPage');
        if (itemsPerPageSelect) {{
            itemsPerPageSelect.addEventListener('change', function() {{
                itemsPerPage = parseInt(this.value);
                currentPage = 1;
                paginate();
            }});
        }}
    }}

    function paginate() {{
        if (!originalRows) return;

        var filtered = originalRows;

        var start = (currentPage - 1) * itemsPerPage;
        var rowsToShow = filtered.slice(start, start + itemsPerPage);

        // Update table view
        var tbody = document.getElementById(bodyId);
        tbody.innerHTML = '';
        rowsToShow.forEach(function(row) {{
            tbody.appendChild(row.cloneNode(true));
        }});

        // Update card view
        var cardsContainer = document.getElementById(tableId + '-cards');
        if (cardsContainer) {{
            renderCards(rowsToShow, cardsContainer);
        }}

        var paginationInfo = document.getElementById(tableId + '-paginationInfo');
        if (filtered.length > 0) {{
            paginationInfo.textContent = 'Showing ' + (start + 1) + '-' + (start + rowsToShow.length) + ' of ' + filtered.length;
        }} else {{
            paginationInfo.textContent = 'No records found';
        }}

        var totalPages = Math.ceil(filtered.length / itemsPerPage);
        renderPagination(totalPages);
    }}

    function renderCards(rows, container) {{
        container.innerHTML = '';

        rows.forEach(function(row) {{
            var cells = Array.from(row.cells);
            var card = document.createElement('div');
            card.className = 'data-card';

            var cardContent = '';
            cells.forEach(function(cell, index) {{
                if (headerTexts[index]) {{
                    var cellHtml = cell.innerHTML;
                    cardContent += '<div class=""card-row"">';
                    cardContent += '<div class=""card-label"">' + headerTexts[index] + '</div>';
                    cardContent += '<div class=""card-value"">' + cellHtml + '</div>';
                    cardContent += '</div>';
                }}
            }});

            card.innerHTML = cardContent;
            container.appendChild(card);
        }});
    }}

    function renderPagination(totalPages) {{
        var container = document.getElementById(tableId + '-pagination');
        container.innerHTML = '';

        if (totalPages <= 1) return;

        var maxVisiblePages = 3;
        var startPage = Math.max(currentPage - Math.floor(maxVisiblePages / 2), 1);
        var endPage = startPage + maxVisiblePages - 1;

        if (endPage > totalPages) {{
            endPage = totalPages;
            startPage = Math.max(endPage - maxVisiblePages + 1, 1);
        }}

        var prevLi = document.createElement('li');
        prevLi.className = 'page-item' + (currentPage === 1 ? ' disabled' : '');
        prevLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_{tableId}(' + (currentPage - 1) + ')"">&lt;</button>';
        container.appendChild(prevLi);

        for (var i = startPage; i <= endPage; i++) {{
            var li = document.createElement('li');
            li.className = 'page-item' + (i === currentPage ? ' active' : '');
            li.innerHTML = '<button class=""page-link"" onclick=""window.changePage_{tableId}(' + i + ')"">' + i + '</button>';
            container.appendChild(li);
        }}

        var nextLi = document.createElement('li');
        nextLi.className = 'page-item' + (currentPage === totalPages ? ' disabled' : '');
        nextLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_{tableId}(' + (currentPage + 1) + ')"">&gt;</button>';
        container.appendChild(nextLi);
    }}

    function sortColumn(colIndex) {{
        if (!originalRows) return;

        if (sortedColumn === colIndex) {{
            sortAsc = !sortAsc;
        }} else {{
            sortedColumn = colIndex;
            sortAsc = defaultSortAsc;
        }}

        // Reset icons
        document.querySelectorAll('#' + tableId + ' .sort-icon')
            .forEach(function(i) {{ 
                i.className = ""bi bi-caret-down-fill fs06 text-body-tertiary"";
            }});

        // Update clicked icon
        var table = document.getElementById(tableId);
        var headers = Array.from(table.querySelectorAll('thead th'));
        var targetHeader = headers[colIndex];
        var icon = targetHeader ? targetHeader.querySelector('.sort-icon') : null;
        
        if (icon) {{
            icon.className = sortAsc
                ? ""bi bi-caret-up-fill fs06 text-dark""
                : ""bi bi-caret-down-fill fs06 text-dark"";
        }}

        // Sort array
        originalRows.sort(function(a, b) {{
            var aText = a.cells[colIndex] ? a.cells[colIndex].innerText.trim().toLowerCase() : """";
            var bText = b.cells[colIndex] ? b.cells[colIndex].innerText.trim().toLowerCase() : """";

            // Number
            var an = parseFloat(aText);
            var bn = parseFloat(bText);
            if (!isNaN(an) && !isNaN(bn))
                return sortAsc ? an - bn : bn - an;

            // Date
            var ad = Date.parse(aText);
            var bd = Date.parse(bText);
            if (!isNaN(ad) && !isNaN(bd))
                return sortAsc ? ad - bd : bd - ad;

            // String
            return sortAsc
                ? aText.localeCompare(bText)
                : bText.localeCompare(aText);
        }});

        // Refresh pagination from sorted rows
        currentPage = 1;
        paginate();
    }}

    window.changePage_{tableId} = function(p) {{
        currentPage = p;
        paginate();
    }};

    if (document.readyState === 'loading') {{
        document.addEventListener('DOMContentLoaded', init);
    }} else {{
        init();
    }}
}})();
</script>";
        }

        private string GenerateCSS(string tableId, TagHelperContext context)
        {
            var cardGlobalCss = @"
<style id='datatable-card-global-css'>
/* Card View Styles - Global */
.card-view {
    display: none;
}

.data-card {
    background: #ffffff;
    border: 1px solid #dee2e6;
    border-radius: 8px;
    padding: 1rem;
    margin-bottom: 1rem;
    box-shadow: 0 2px 4px rgba(0,0,0,0.05);
    transition: box-shadow 0.2s;
}

.data-card:hover {
    box-shadow: 0 4px 8px rgba(0,0,0,0.1);
}

.card-row {
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding: 0.5rem 0;
    border-bottom: 1px solid #f0f0f0;
}

.card-row:last-child {
    border-bottom: none;
}

.card-label {
    font-weight: 600;
    font-size: 0.875rem;
    color: #495057;
    flex: 0 0 40%;
}

.card-value {
    font-size: 0.875rem;
    color: #212529;
    flex: 1;
    text-align: right;
}

/* Responsive behavior */
@media screen and (max-width: 768px) {
    .datatable-wrapper > .table-view {
        display: none !important;
    }

    .datatable-wrapper > .card-view {
        display: block !important;
    }

    .datatable-wrapper .pagination {
        justify-content: center !important;
        margin-top: 1rem;
    }

    .datatable-wrapper #paginationInfo {
        margin-bottom: 0.5rem;
    }
}

@media screen and (min-width: 769px) {
    .datatable-wrapper > .table-view {
        display: block !important;
    }

    .datatable-wrapper > .card-view {
        display: none !important;
    }
}
</style>";

            // Only add global CSS once
            var globalCssOutput = "";
            if (!context.Items.ContainsKey("CardCssAdded"))
            {
                context.Items["CardCssAdded"] = true;
                globalCssOutput = cardGlobalCss;
            }

            return $@"
{globalCssOutput}
<style>
#{tableId} th, #{tableId} td {{ vertical-align: middle; text-align: center; white-space: normal; word-break: break-word; border-color: #dee2e6; }}
#{tableId} thead th {{ background-color: #f8f9fa; font-weight: 600; font-size: 0.9rem; white-space: nowrap; }}
#{tableId} tbody td {{ font-size: 0.875rem; }}
#{tableId} tbody tr:hover {{ background-color: #f1f3f5; }}
.fs06 {{ font-size: 0.6rem; }}
.text-body-tertiary {{ color: #adb5bd !important; }}
</style>";
        }
    }

    [HtmlTargetElement("dt-thead", ParentTag = "datatable")]
    public class DataTableTheadTagHelper : TagHelper
    {
        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            var childContent = await output.GetChildContentAsync();
            output.TagName = "thead";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("class", "table-light text-center align-middle");
            output.Content.SetHtmlContent(childContent.GetContent());
        }
    }

    [HtmlTargetElement("dt-tbody", ParentTag = "datatable")]
    public class DataTableTbodyTagHelper : TagHelper
    {
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            var tableId = context.Items.ContainsKey("TableId") ? context.Items["TableId"].ToString() : "dataTable";
            output.TagName = "tbody";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("id", $"{tableId}Body");
        }
    }

    [HtmlTargetElement("dt-th", ParentTag = "tr")]
    public class DataTableThTagHelper : TagHelper
    {
        [HtmlAttributeName("sortable")]
        public bool Sortable { get; set; }

        [HtmlAttributeName("col")]
        public int Col { get; set; }

        [HtmlAttributeName("width")]
        public string Width { get; set; }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            var childContent = await output.GetChildContentAsync();
            var title = childContent.GetContent().Trim();

            var tableId = context.Items.ContainsKey("TableId") ? context.Items["TableId"].ToString() : "dataTable";

            output.TagName = "th";
            output.Attributes.Clear();

            if (Col > 0 && Col <= 12)
            {
                output.Attributes.SetAttribute("class", $"col-{Col}");
            }

            if (!string.IsNullOrEmpty(Width))
            {
                output.Attributes.SetAttribute("style", $"width: {Width}px;");
            }

            if (Sortable)
            {
                // Add a data attribute to mark it as sortable
                output.Attributes.SetAttribute("sortable", "true");

                var html = $@"<div class=""d-flex justify-content-center align-items-center"">
                        <span>{title}</span>
                        <span class=""ps-1 sort-trigger"" style=""cursor: pointer;"">
                            <i class=""bi bi-caret-down-fill fs06 text-body-tertiary sort-icon""></i>
                        </span>
                    </div>";
                output.Content.SetHtmlContent(html);
            }
            else
            {
                output.Content.SetContent(title);
            }
        }
    }
}