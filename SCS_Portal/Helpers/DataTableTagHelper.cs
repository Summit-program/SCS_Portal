using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text;

namespace SCS_Portal.Helpers
{
    /// <summary>
    /// Client-side DataTable - for Master data (rooms, cars, equipment)
    /// All data rendered, JavaScript handles pagination/sorting
    /// Default sort: ASC
    /// </summary>
    [HtmlTargetElement("datatable")]
    public class DataTableTagHelper : TagHelper
    {
        [HtmlAttributeName("id")]
        public string Id { get; set; } = "dataTable";

        [HtmlAttributeName("page-size")]
        public int PageSize { get; set; } = 10;

        [HtmlAttributeName("enable-card-view")]
        public bool EnableCardView { get; set; } = true;

        [HtmlAttributeName("paginate")]
        public bool Paginate { get; set; } = true;

        [HtmlAttributeName("sorting-direction")]
        public string SortingDirection { get; set; } = "asc";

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

            // Card view (mobile)
            if (EnableCardView)
            {
                html.AppendLine($@"<div class=""card-view"" id=""{Id}-cards""></div>");
            }

            // Pagination controls
            if (Paginate)
            {
                html.AppendLine($@"
                <div class=""d-flex justify-content-between align-items-center mt-3"">
                    <div class=""d-flex align-items-center gap-2"">
                        <div id=""{Id}-paginationInfo"" class=""text-muted small""></div>
                        <div class=""d-flex align-items-center gap-1 ms-3"">
                            <span class=""text-muted small"">Show:</span>
                            <select id=""{Id}-pageSize"" class=""form-select form-select-sm"" style=""width: auto;"">
                                <option value=""5"" {(PageSize == 5 ? "selected" : "")}>5</option>
                                <option value=""10"" {(PageSize == 10 ? "selected" : "")}>10</option>
                                <option value=""25"" {(PageSize == 25 ? "selected" : "")}>25</option>
                                <option value=""50"" {(PageSize == 50 ? "selected" : "")}>50</option>
                                <option value=""100"" {(PageSize == 100 ? "selected" : "")}>100</option>
                            </select>
                        </div>
                    </div>
                    <ul class=""pagination pagination-sm mb-0"" id=""{Id}-pagination""></ul>
                </div>");
            }

            html.AppendLine(GenerateClientSideJS(Id, Paginate ? PageSize : -1, SortingDirection));
            html.AppendLine(GenerateCSS(Id, context));

            output.Content.SetHtmlContent(html.ToString());
        }

        private string GenerateClientSideJS(string tableId, int pageSize, string sortingDirection = "asc")
        {
            var bodyId = $"{tableId}Body";
            var defaultSortAsc = sortingDirection.Equals("desc", StringComparison.OrdinalIgnoreCase) ? "false" : "true";

            return $@"
<script>
(function() {{
    var tableId = '{tableId}';
    var bodyId = '{bodyId}';
    var originalRows = null;
    var filteredRows = null;
    var currentPage = 1;
    var pageSize = {(pageSize == -1 ? "Number.MAX_SAFE_INTEGER" : pageSize.ToString())};
    var sortedColumn = -1;
    var sortAsc = {defaultSortAsc};
    var headerTexts = [];

    function init() {{
        var tbody = document.getElementById(bodyId);
        if (!tbody) return;

        originalRows = Array.from(tbody.querySelectorAll('tr'));
        filteredRows = originalRows.slice();

        var table = document.getElementById(tableId);
        var headers = table.querySelectorAll('thead th');
        headers.forEach(function(th) {{
            var text = th.textContent.trim().replace(/[▲▼]/g, '').trim();
            headerTexts.push(text);
        }});

        var sortableHeaders = table.querySelectorAll('thead th[sortable=""true""]');
        sortableHeaders.forEach(function(th) {{
            var colIndex = Array.from(th.parentElement.children).indexOf(th);
            var sortTrigger = th.querySelector('.sort-trigger');
            if (sortTrigger) {{
                sortTrigger.onclick = function() {{ sortColumn(colIndex); }};
            }}
        }});

        // Initial sort on first sortable column
        if (sortableHeaders.length > 0) {{
            var firstSortableHeader = sortableHeaders[0];
            var firstSortableColIndex = Array.from(firstSortableHeader.parentElement.children).indexOf(firstSortableHeader);
            sortColumn(firstSortableColIndex, sortAsc);
        }} else {{
            paginate();
        }}

        // Items per page change
        var pageSizeSelect = document.getElementById(tableId + '-pageSize');
        if (pageSizeSelect) {{
            pageSizeSelect.addEventListener('change', function() {{
                pageSize = parseInt(this.value);
                currentPage = 1;
                paginate();
            }});
        }}

        // Search functionality
        var searchInput = document.getElementById(tableId + '-search');
        if (searchInput) {{
            searchInput.addEventListener('input', function() {{
                var searchTerm = this.value.toLowerCase();
                filteredRows = originalRows.filter(function(row) {{
                    return row.innerText.toLowerCase().includes(searchTerm);
                }});
                currentPage = 1;
                paginate();
            }});
        }}
    }}

    // External filter API: pass a function(row) that returns true/false
    window[tableId + '_filter'] = function(filterFn) {{
        if (!originalRows) return;
        if (filterFn) {{
            filteredRows = originalRows.filter(filterFn);
        }} else {{
            filteredRows = originalRows.slice();
        }}
        currentPage = 1;
        paginate();
    }};

    // External reinit API: re-read rows from tbody (useful after dynamic AJAX population)
    window[tableId + '_reinit'] = function() {{
        var tbody = document.getElementById(bodyId);
        if (!tbody) return;
        originalRows = Array.from(tbody.querySelectorAll('tr'));
        filteredRows = originalRows.slice();
        currentPage = 1;
        paginate();
    }};

    // Returns the current filtered+sorted rows (DOM nodes in display order)
    window[tableId + '_getFilteredRows'] = function() {{
        return filteredRows ? filteredRows.slice() : [];
    }};

    function paginate() {{
        if (!filteredRows) return;

        var totalCount = filteredRows.length;
        var start = (currentPage - 1) * pageSize;
        var rowsToShow = filteredRows.slice(start, start + pageSize);

        var tbody = document.getElementById(bodyId);
        tbody.innerHTML = '';
        rowsToShow.forEach(function(row) {{
            tbody.appendChild(row.cloneNode(true));
        }});

        // Card view
        var cardsContainer = document.getElementById(tableId + '-cards');
        if (cardsContainer) {{
            renderCards(rowsToShow, cardsContainer);
        }}

        // Pagination info
        var paginationInfo = document.getElementById(tableId + '-paginationInfo');
        if (filteredRows.length > 0) {{
            var end = start + rowsToShow.length;
            paginationInfo.textContent = 'Showing ' + (start + 1) + '-' + end + ' of ' + totalCount;
        }} else {{
            paginationInfo.textContent = 'No records found';
        }}

        var totalPages = Math.ceil(totalCount / pageSize);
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

    function renderPagination(totalPages) {{
        var container = document.getElementById(tableId + '-pagination');
        container.innerHTML = '';
        if (totalPages <= 1) return;

        // Previous
        var prevLi = document.createElement('li');
        prevLi.className = 'page-item' + (currentPage === 1 ? ' disabled' : '');
        prevLi.innerHTML = '<button class=""page-link"">&lt;</button>';
        prevLi.onclick = function() {{ if (currentPage > 1) {{ currentPage--; paginate(); }} }};
        container.appendChild(prevLi);

        // Always show first page
        container.appendChild(createPageItem(1));

        // Ellipsis if current page is far from first
        if (currentPage > 2) {{
            container.appendChild(createEllipsis());
        }}

        // Current page (if not first or last)
        if (currentPage !== 1 && currentPage !== totalPages) {{
            container.appendChild(createPageItem(currentPage));
        }}

        // Ellipsis if current page is far from last
        if (currentPage < totalPages - 1) {{
            container.appendChild(createEllipsis());
        }}

        // Always show last page
        if (totalPages > 1) {{
            container.appendChild(createPageItem(totalPages));
        }}

        // Next
        var nextLi = document.createElement('li');
        nextLi.className = 'page-item' + (currentPage === totalPages ? ' disabled' : '');
        nextLi.innerHTML = '<button class=""page-link"">&gt;</button>';
        nextLi.onclick = function() {{ if (currentPage < totalPages) {{ currentPage++; paginate(); }} }};
        container.appendChild(nextLi);
    }}

    function createPageItem(page) {{
        var li = document.createElement('li');
        li.className = 'page-item' + (page === currentPage ? ' active' : '');
        li.innerHTML = '<button class=""page-link"">' + page + '</button>';
        (function(p) {{
            li.onclick = function() {{ currentPage = p; paginate(); }};
        }})(page);
        return li;
    }}

    function createEllipsis() {{
        var li = document.createElement('li');
        li.className = 'page-item disabled';
        li.innerHTML = '<span class=""page-link"">...</span>';
        return li;
    }}

    function sortColumn(colIndex, initDir) {{
        if (!filteredRows) return;

        if (initDir !== undefined) {{
            sortedColumn = colIndex;
            sortAsc = initDir;
        }} else if (sortedColumn === colIndex) {{
            sortAsc = !sortAsc;
        }} else {{
            sortedColumn = colIndex;
            sortAsc = true;
        }}

        // Reset all icons
        document.querySelectorAll('#' + tableId + ' .sort-icon').forEach(function(i) {{
            i.className = 'bi bi-caret-down-fill fs06 text-body-tertiary sort-icon';
        }});

        // Update clicked column icon
        var table = document.getElementById(tableId);
        var headers = Array.from(table.querySelectorAll('thead th'));
        var targetHeader = headers[colIndex];
        var icon = targetHeader ? targetHeader.querySelector('.sort-icon') : null;
        if (icon) {{
            icon.className = sortAsc ? 'bi bi-caret-up-fill fs06 text-dark sort-icon' : 'bi bi-caret-down-fill fs06 text-dark sort-icon';
        }}

        var _asc = sortAsc;
        var _moMap = {{'jan':0,'feb':1,'mar':2,'apr':3,'may':4,'jun':5,'jul':6,'aug':7,'sep':8,'oct':9,'nov':10,'dec':11}};

        function toTs(s) {{
            var p = s.split(' ');
            if (p.length >= 3 && _moMap[p[1] ? p[1].toLowerCase() : ''] !== undefined) {{
                var mo = _moMap[p[1].toLowerCase()];
                var dy = parseInt(p[0]), yr = parseInt(p[2]);
                if (dy > 0 && yr > 0) {{
                    if (yr < 100) yr += 2000;
                    var tc = p[3] ? p[3].split(':') : [];
                    return new Date(yr, mo, dy, parseInt(tc[0])||0, parseInt(tc[1])||0).getTime();
                }}
            }}
            return NaN;
        }}

        // Sort
        filteredRows.sort(function(a, b) {{
            var aRaw = a.cells[colIndex] ? a.cells[colIndex].innerText.trim() : '';
            var bRaw = b.cells[colIndex] ? b.cells[colIndex].innerText.trim() : '';

            var at = toTs(aRaw), bt = toTs(bRaw);
            if (!isNaN(at) && !isNaN(bt)) return _asc ? at - bt : bt - at;

            var am = aRaw.replace(/,/g,'').match(/^-?[\d.]+/);
            var bm = bRaw.replace(/,/g,'').match(/^-?[\d.]+/);
            if (am && bm) {{
                var an = parseFloat(am[0]), bn = parseFloat(bm[0]);
                if (!isNaN(an) && !isNaN(bn)) return _asc ? an - bn : bn - an;
            }}

            var aL = aRaw.toLowerCase(), bL = bRaw.toLowerCase();
            return _asc ? aL.localeCompare(bL) : bL.localeCompare(aL);
        }});

        // Also sort original rows to maintain consistency
        originalRows = filteredRows.slice();
        currentPage = 1;
        paginate();
    }}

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
#{tableId} th, #{tableId} td {{ vertical-align: middle; text-align: center; white-space: normal; word-break: break-word; }}
#{tableId} thead th {{ background-color: #f8f9fa; font-weight: 600; font-size: 0.9rem; white-space: nowrap; }}
#{tableId} tbody td {{ font-size: 0.875rem; }}
#{tableId} tbody tr:hover {{ background-color: #f1f3f5; }}
</style>";
        }
    }

    // ============================================
    // SHARED TAG HELPERS (used by both datatable and datatable-server)
    // ============================================

    [HtmlTargetElement("dt-thead", ParentTag = "datatable")]
    [HtmlTargetElement("dt-thead", ParentTag = "datatable-server")]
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
    [HtmlTargetElement("dt-tbody", ParentTag = "datatable-server")]
    public class DataTableTbodyTagHelper : TagHelper
    {
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            var tableId = context.Items.ContainsKey("TableId") ? context.Items["TableId"]?.ToString() : "dataTable";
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
        public string? Width { get; set; }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            var childContent = await output.GetChildContentAsync();
            var title = childContent.GetContent().Trim();

            output.TagName = "th";
            output.Attributes.Clear();

            if (Col > 0 && Col <= 12)
                output.Attributes.SetAttribute("class", $"col-{Col}");

            if (!string.IsNullOrEmpty(Width))
                output.Attributes.SetAttribute("style", $"width: {Width}px;");

            if (Sortable)
            {
                output.Attributes.SetAttribute("sortable", "true");
                output.Content.SetHtmlContent($@"
                    <div class=""d-flex justify-content-center align-items-center"">
                        <span>{title}</span>
                        <span class=""ps-1 sort-trigger"" style=""cursor: pointer;"">
                            <i class=""bi bi-caret-down-fill fs06 text-body-tertiary sort-icon""></i>
                        </span>
                    </div>");
            }
            else
            {
                output.Content.SetContent(title);
            }
        }
    }
}
