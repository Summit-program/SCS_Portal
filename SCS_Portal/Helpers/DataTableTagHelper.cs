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

        [HtmlAttributeName("total-count")]
        public int? TotalCount { get; set; }

        [HtmlAttributeName("sort-direction")]
        public string SortDirection { get; set; } = "asc";

        [HtmlAttributeName("enable-card-view")]
        public bool EnableCardView { get; set; } = true;

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            context.Items["TableId"] = Id;
            context.Items["EnableCardView"] = EnableCardView;
            context.Items["TotalCount"] = TotalCount;

            var childContent = await output.GetChildContentAsync();
            var innerContent = childContent.GetContent();

            output.TagName = "div";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("class", "datatable-wrapper");

            var html = new StringBuilder();

            // Table view (desktop)
            html.AppendLine($@"<div class=""table-view"">");
            html.AppendLine(@"<div class=""table-responsive"">");
            var dataTotal = TotalCount.HasValue ? $@" data-total=""{TotalCount.Value}""" : "";
            html.AppendLine($@"<table class=""table table-striped table-hover align-middle mb-0 small"" id=""{Id}"" data-server-side=""true""{dataTotal}>");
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
    var serverSideReload = false; // Will be set in init()

    function init() {{
        var tbody = document.getElementById(bodyId);
        if (!tbody) {{
            console.error('tbody not found:', bodyId);
            return;
        }}

        // Check server-side mode AFTER table is loaded
        var table = document.getElementById(tableId);
        serverSideReload = table?.dataset.serverSide === 'true';
    
        // ✅ FIX: Read current page from URL BEFORE doing anything else
        if (serverSideReload) {{
            var url = new URL(window.location.href);
            var params = url.searchParams;
            var pageParam = tableId.replace('Table', '') + 'Page';
            var urlPage = params.get(pageParam);
            if (urlPage) {{
                currentPage = parseInt(urlPage);
            }}
        }}
    
        console.log('Table:', tableId, 'Server-side:', serverSideReload, 'Current page:', currentPage);

        originalRows = Array.from(tbody.querySelectorAll('tr'));

        var headers = table.querySelectorAll('thead th');
        headers.forEach(function(th) {{
            var text = th.textContent.trim();
            text = text.replace(/[▲▼]/g, '').trim();
            headerTexts.push(text);
        }});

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

        // ✅ FIX: For server-side tables, just call paginate() directly without sorting
        if (serverSideReload) {{
            paginate();
        }} else {{
            // For client-side tables, do the initial sort
            if (sortableHeaders.length > 0) {{
                var firstSortableHeader = sortableHeaders[0];
                var firstSortableColIndex = Array.from(firstSortableHeader.parentElement.children).indexOf(firstSortableHeader);
                sortColumn(firstSortableColIndex);
            }} else {{
                paginate();
            }}
        }}

        var itemsPerPageSelect = document.getElementById(tableId + '-itemsPerPage');
        if (itemsPerPageSelect) {{
            itemsPerPageSelect.addEventListener('change', function() {{
                var newPageSize = parseInt(this.value);
                itemsPerPage = newPageSize;
                currentPage = 1;
            
                console.log('Page size changed to:', newPageSize, 'Server-side:', serverSideReload);
            
                if (serverSideReload) {{
                    reloadWithPageSize(newPageSize);
                }} else {{
                    paginate();
                }}
            }});
        }}
    }}

    // ✅ FIX: Function to reload page with new page size
    function reloadWithPageSize(pageSize) {{
        var url = new URL(window.location.href);
        var params = url.searchParams;
        
        // Update the page size parameter for this specific table
        var pageSizeParam = tableId.replace('Table', '') + 'PageSize';
        params.set(pageSizeParam, pageSize);
        
        // Reset to page 1 when changing page size
        var pageParam = tableId.replace('Table', '') + 'Page';
        params.set(pageParam, '1');
        
        console.log('Reloading with URL:', url.toString()); // Debug log
        window.location.href = url.toString();
    }}

    function paginate() {{
        if (!originalRows) return;

        var filtered = originalRows;
        var table = document.getElementById(tableId);
        var totalCount = table && table.dataset.total ? parseInt(table.dataset.total) : filtered.length;

        // ✅ FIX: For server-side tables, don't slice the rows - they're already paginated!
        var start, rowsToShow;
    
        if (serverSideReload) {{
            // Server already sent the correct page of data
            rowsToShow = filtered;
            start = (currentPage - 1) * itemsPerPage;
        }} else {{
            // Client-side pagination - slice the rows
            start = (currentPage - 1) * itemsPerPage;
            rowsToShow = filtered.slice(start, start + itemsPerPage);
        }}

        var tbody = document.getElementById(bodyId);
        tbody.innerHTML = '';
        rowsToShow.forEach(function(row) {{
            tbody.appendChild(row.cloneNode(true));
        }});

        var cardsContainer = document.getElementById(tableId + '-cards');
        if (cardsContainer) {{
            renderCards(rowsToShow, cardsContainer);
        }}

        var paginationInfo = document.getElementById(tableId + '-paginationInfo');

        if (filtered.length > 0) {{
            var end = start + rowsToShow.length;
            paginationInfo.textContent = 'Showing ' + (start + 1) + '-' + end + ' of ' + totalCount;
        }} else {{
            paginationInfo.textContent = 'No records found';
        }}

        var totalPages = Math.ceil(totalCount / itemsPerPage);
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

        // Previous button
        var prevLi = document.createElement('li');
        prevLi.className = 'page-item' + (currentPage === 1 ? ' disabled' : '');
        prevLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_' + tableId + '(' + (currentPage - 1) + ')"">&lt;</button>';
        container.appendChild(prevLi);

        // If 5 or fewer pages, show all
        if (totalPages <= 5) {{
            for (var i = 1; i <= totalPages; i++) {{
                var li = document.createElement('li');
                li.className = 'page-item' + (i === currentPage ? ' active' : '');
                li.innerHTML = '<button class=""page-link"" onclick=""window.changePage_' + tableId + '(' + i + ')"">' + i + '</button>';
                container.appendChild(li);
            }}
        }} else {{
            // Always show first page
            var firstLi = document.createElement('li');
            firstLi.className = 'page-item' + (currentPage === 1 ? ' active' : '');
            firstLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_' + tableId + '(1)"">1</button>';
            container.appendChild(firstLi);

            // Show ellipsis if current page is not 2
            if (currentPage > 2) {{
                var ellipsisLi = document.createElement('li');
                ellipsisLi.className = 'page-item disabled';
                ellipsisLi.innerHTML = '<span class=""page-link"">...</span>';
                container.appendChild(ellipsisLi);
            }}

            // Show current page only if it's not first or last
            if (currentPage !== 1 && currentPage !== totalPages) {{
                var currentLi = document.createElement('li');
                currentLi.className = 'page-item active';
                currentLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_' + tableId + '(' + currentPage + ')"">' + currentPage + '</button>';
                container.appendChild(currentLi);
            }}

            // Show ellipsis if current page is not second-to-last
            if (currentPage < totalPages - 1) {{
                var ellipsisLi2 = document.createElement('li');
                ellipsisLi2.className = 'page-item disabled';
                ellipsisLi2.innerHTML = '<span class=""page-link"">...</span>';
                container.appendChild(ellipsisLi2);
            }}

            // Always show last page
            var lastLi = document.createElement('li');
            lastLi.className = 'page-item' + (currentPage === totalPages ? ' active' : '');
            lastLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_' + tableId + '(' + totalPages + ')"">' + totalPages + '</button>';
            container.appendChild(lastLi);
        }}

        // Next button
        var nextLi = document.createElement('li');
        nextLi.className = 'page-item' + (currentPage === totalPages ? ' disabled' : '');
        nextLi.innerHTML = '<button class=""page-link"" onclick=""window.changePage_' + tableId + '(' + (currentPage + 1) + ')"">&gt;</button>';
        container.appendChild(nextLi);
    }}

    function sortColumn(colIndex) {{
        if (!originalRows) return;

        if (sortedColumn === colIndex) {{
            sortAsc = !sortAsc;
        }} else {{
            sortedColumn = colIndex;
            sortAsc = !defaultSortAsc;
        }}

        // Reset all icons
        document.querySelectorAll('#' + tableId + ' .sort-icon')
            .forEach(function(i) {{ 
                i.className = ""bi bi-caret-down-fill fs06 text-body-tertiary"";
            }});

        // Update clicked column icon
        var table = document.getElementById(tableId);
        var headers = Array.from(table.querySelectorAll('thead th'));
        var targetHeader = headers[colIndex];
        var icon = targetHeader ? targetHeader.querySelector('.sort-icon') : null;
    
        if (icon) {{
            icon.className = sortAsc
                ? ""bi bi-caret-up-fill fs06 text-dark""
                : ""bi bi-caret-down-fill fs06 text-dark"";
        }}

        // Sort the rows
        originalRows.sort(function(a, b) {{
            var aText = a.cells[colIndex] ? a.cells[colIndex].innerText.trim().toLowerCase() : """";
            var bText = b.cells[colIndex] ? b.cells[colIndex].innerText.trim().toLowerCase() : """";

            var an = parseFloat(aText);
            var bn = parseFloat(bText);
            if (!isNaN(an) && !isNaN(bn))
                return sortAsc ? an - bn : bn - an;

            var ad = Date.parse(aText);
            var bd = Date.parse(bText);
            if (!isNaN(ad) && !isNaN(bd))
                return sortAsc ? ad - bd : bd - ad;

            return sortAsc
                ? aText.localeCompare(bText)
                : bText.localeCompare(aText);
        }});
        paginate();
    }}

    window.changePage_{tableId} = function(p) {{
    if (serverSideReload) {{
        var url = new URL(window.location.href);
        var params = url.searchParams;
        
        // Update the page parameter for this specific table
        var pageParam = tableId.replace('Table', '') + 'Page';
        params.set(pageParam, p);
        
        console.log('Changing to page:', p, 'URL:', url.toString());
        window.location.href = url.toString();
    }} else {{
        // Client-side pagination
        currentPage = p;
        paginate();
    }}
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