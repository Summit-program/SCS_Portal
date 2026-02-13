using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text;
using System.Text.Json;

namespace SCS_Portal.Helpers
{
    /// <summary>
    /// Server-side DataTable - fetches data from API, sorting/pagination at database level.
    /// Zero controller code needed for sorting/pagination.
    ///
    /// Usage:
    /// <datatable-server id="pendingTable"
    ///                   api-url="/api/datatable/bookings"
    ///                   api-params='{"status":"pending","empId":123}'
    ///                   columns="ID:booking_id, Title:booking_title, Room, From:booking_from, To:booking_to, Actions"
    ///                   row-template="pendingRowTemplate">
    /// </datatable-server>
    ///
    /// Column format: "DisplayName:sort_field" for sortable, "DisplayName" for non-sortable.
    /// Then define the row template in your view's Scripts section.
    /// </summary>
    [HtmlTargetElement("datatable-server")]
    public class DataTableServerTagHelper : TagHelper
    {
        [HtmlAttributeName("id")]
        public string Id { get; set; } = "dataTable";

        /// <summary>
        /// API endpoint URL (e.g., "/api/datatable/bookings")
        /// </summary>
        [HtmlAttributeName("api-url")]
        public string ApiUrl { get; set; } = "";

        /// <summary>
        /// Additional API parameters as JSON (e.g., {"status":"pending","empId":123})
        /// </summary>
        [HtmlAttributeName("api-params")]
        public string ApiParams { get; set; } = "{}";

        /// <summary>
        /// Comma-separated column definitions.
        /// Format: "DisplayName:sort_field" for sortable columns, "DisplayName" for non-sortable.
        /// Example: "ID:booking_id, Title:booking_title, Room, From:booking_from"
        /// </summary>
        [HtmlAttributeName("columns")]
        public string Columns { get; set; } = "";

        /// <summary>
        /// JavaScript function name that renders a table row.
        /// Function signature: function(item, index) { return '<td>...</td><td>...</td>'; }
        /// </summary>
        [HtmlAttributeName("row-template")]
        public string RowTemplate { get; set; } = "";

        [HtmlAttributeName("page-size")]
        public int PageSize { get; set; } = 10;

        [HtmlAttributeName("enable-search")]
        public bool EnableSearch { get; set; } = true;

        [HtmlAttributeName("enable-card-view")]
        public bool EnableCardView { get; set; } = true;

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            var rawColumns = Columns.Split(',', StringSplitOptions.None).Select(c => c.Trim()).ToList();
            var columnList = new List<string>();
            var sortableList = new List<string>();

            foreach (var raw in rawColumns)
            {
                var parts = raw.Split(':', 2);
                columnList.Add(parts[0].Trim());
                sortableList.Add(parts.Length > 1 ? parts[1].Trim() : "");
            }

            output.TagName = "div";
            output.Attributes.Clear();
            output.Attributes.SetAttribute("class", "datatable-ajax-wrapper");
            output.Attributes.SetAttribute("id", $"{Id}-wrapper");

            var html = new StringBuilder();

            // Search box
            if (EnableSearch)
            {
                html.AppendLine($@"
                <div class=""d-flex justify-content-end mb-3"">
                    <div class=""col-12 col-md-4 col-lg-3"">
                        <div class=""input-group input-group-sm"">
                            <input type=""text"" class=""form-control"" placeholder=""Search..."" id=""{Id}-search"">
                            <button class=""btn btn-dark"" type=""button""><i class=""bi bi-search""></i></button>
                        </div>
                    </div>
                </div>");
            }

            // Table view (desktop)
            html.AppendLine($@"<div class=""table-view"">");
            html.AppendLine($@"<div class=""table-responsive"">");
            html.AppendLine($@"<table class=""table table-striped table-hover align-middle mb-0 small"" id=""{Id}"">");

            // Header
            html.AppendLine("<thead class=\"table-light\"><tr>");
            for (int i = 0; i < columnList.Count; i++)
            {
                var col = columnList[i];
                var sortField = i < sortableList.Count ? sortableList[i] : "";
                var isSortable = !string.IsNullOrEmpty(sortField);

                if (isSortable)
                {
                    html.AppendLine($@"
                    <th data-sort-field=""{sortField}"" style=""cursor:pointer"" onclick=""{Id}_sort('{sortField}')"">
                        <div class=""d-flex justify-content-center align-items-center"">
                            <span>{col}</span>
                            <span class=""ps-1""><i class=""bi bi-caret-down-fill fs06 text-body-tertiary sort-icon"" data-field=""{sortField}""></i></span>
                        </div>
                    </th>");
                }
                else
                {
                    html.AppendLine($@"<th>{col}</th>");
                }
            }
            html.AppendLine("</tr></thead>");

            // Body (filled by JS)
            html.AppendLine($@"<tbody id=""{Id}-body""></tbody>");
            html.AppendLine("</table></div></div>");

            // Card view (mobile)
            if (EnableCardView)
            {
                html.AppendLine($@"<div class=""card-view"" id=""{Id}-cards""></div>");
            }

            // Pagination controls
            html.AppendLine($@"
            <div class=""d-flex flex-column flex-md-row justify-content-between align-items-center mt-3 gap-2"">
                <div class=""d-flex align-items-center gap-2 order-2 order-md-1"">
                    <div id=""{Id}-info"" class=""text-muted small"">Loading...</div>
                    <div class=""d-flex align-items-center gap-1 ms-3"">
                        <span class=""text-muted small d-none d-md-inline"">Show:</span>
                        <select id=""{Id}-pageSize"" class=""form-select form-select-sm"" style=""width:auto"">
                            <option value=""5"" {(PageSize == 5 ? "selected" : "")}>5</option>
                            <option value=""10"" {(PageSize == 10 ? "selected" : "")}>10</option>
                            <option value=""25"" {(PageSize == 25 ? "selected" : "")}>25</option>
                            <option value=""50"" {(PageSize == 50 ? "selected" : "")}>50</option>
                        </select>
                    </div>
                </div>
                <ul class=""pagination pagination-sm mb-0 order-1 order-md-2"" id=""{Id}-pagination""></ul>
            </div>");

            // JavaScript
            html.AppendLine(GenerateScript(sortableList, columnList));

            output.Content.SetHtmlContent(html.ToString());
        }

        private string GenerateScript(List<string> sortableList, List<string> columnList)
        {
            var sortableJson = "[" + string.Join(",", sortableList.Select(s => $"'{s}'")) + "]";

            // Handle empty row template
            var rowTemplateName = string.IsNullOrEmpty(RowTemplate) ? "" : RowTemplate;

            return $@"
<script>
(function() {{
    const id = '{Id}';
    const apiUrl = '{ApiUrl}';
    const baseParams = {ApiParams};
    const sortableColumns = {sortableJson};
    const rowTemplateName = '{rowTemplateName}';

    let currentPage = 1;
    let pageSize = {PageSize};
    let sortCol = '';
    let sortDir = 'desc';
    let searchTerm = '';

    // Initialize
    function init() {{
        document.getElementById(id + '-pageSize').addEventListener('change', function() {{
            pageSize = parseInt(this.value);
            currentPage = 1;
            fetchData();
        }});

        const searchInput = document.getElementById(id + '-search');
        if (searchInput) {{
            let debounce;
            searchInput.addEventListener('input', function() {{
                clearTimeout(debounce);
                debounce = setTimeout(() => {{
                    searchTerm = this.value;
                    currentPage = 1;
                    fetchData();
                }}, 300);
            }});
        }}

        fetchData();
    }}

    // Fetch data from API
    function fetchData() {{
        const params = new URLSearchParams({{
            ...baseParams,
            page: currentPage,
            pageSize: pageSize,
            sortCol: sortCol,
            sortDir: sortDir
        }});

        const tbody = document.getElementById(id + '-body');
        tbody.innerHTML = '<tr><td colspan=""100"" class=""text-center py-4""><div class=""spinner-border spinner-border-sm""></div> Loading...</td></tr>';

        fetch(apiUrl + '?' + params.toString())
            .then(r => r.json())
            .then(result => {{
                if (result.success) {{
                    renderTable(result.data);
                    renderPagination(result.totalCount, result.totalPages);
                    updateInfo(result);
                    updateSortIcons();
                }} else {{
                    tbody.innerHTML = '<tr><td colspan=""100"" class=""text-center text-danger py-4"">Error: ' + result.message + '</td></tr>';
                }}
            }})
            .catch(err => {{
                tbody.innerHTML = '<tr><td colspan=""100"" class=""text-center text-danger py-4"">Failed to load data</td></tr>';
                console.error(err);
            }});
    }}

    // Render table rows
function renderTable(data) {{
    const tbody = document.getElementById(id + '-body');

    if (!data || data.length === 0) {{
        tbody.innerHTML = '<tr><td colspan=""100"" class=""text-center py-4 text-muted"">No records found</td></tr>';
        return;
    }}

    // Filter by search term (client-side for current page)
    let filtered = data;
    if (searchTerm) {{
        const term = searchTerm.toLowerCase();
        filtered = data.filter(item =>
            Object.values(item).some(v =>
                v && v.toString().toLowerCase().includes(term)
            )
        );
    }}

    if (filtered.length === 0) {{
        tbody.innerHTML = '<tr><td colspan=""100"" class=""text-center py-4 text-muted"">No matching records</td></tr>';
        return;
    }}

    tbody.innerHTML = '';
    filtered.forEach((item, index) => {{
        const tr = document.createElement('tr');
        const templateFn = rowTemplateName && typeof window[rowTemplateName] === 'function'
            ? window[rowTemplateName]
            : null;
        if (templateFn) {{
            tr.innerHTML = templateFn(item, index);
        }} else {{
            tr.innerHTML = Object.values(item).map(v => '<td>' + (v ?? '') + '</td>').join('');
        }}
        tbody.appendChild(tr);
    }});

    // Render card view
    renderCards(filtered);
}}

    // Render cards for mobile view
    function renderCards(data) {{
        const cardsContainer = document.getElementById(id + '-cards');
        if (!cardsContainer) {{
            return;
        }}

        const columnHeaders = {JsonSerializer.Serialize(columnList)};

        cardsContainer.innerHTML = '';

        data.forEach((item, index) => {{
            const card = document.createElement('div');
            card.className = 'data-card';

            const templateFn = rowTemplateName && typeof window[rowTemplateName] === 'function'
                ? window[rowTemplateName]
                : null;

            let cardContent = '';
            if (templateFn) {{
                try {{
                    // Get row HTML and parse cells
                    const tempDiv = document.createElement('div');
                    const rowHtml = templateFn(item, index);
                        
                    tempDiv.innerHTML = '<table><tr>' + rowHtml + '</tr></table>';
                    const cells = tempDiv.querySelectorAll('td');

                    cells.forEach((cell, cellIndex) => {{
                        if (cellIndex < columnHeaders.length) {{
                            cardContent += '<div class=""card-row"">';
                            cardContent += '<div class=""card-label"">' + columnHeaders[cellIndex] + '</div>';
                            cardContent += '<div class=""card-value"">' + cell.innerHTML + '</div>';
                            cardContent += '</div>';
                        }}
                    }});
                }} catch (err) {{
                    console.error('Error rendering card:', err);
                    cardContent = '<div class=""text-danger"">Error rendering card</div>';
                }}
            }} else {{
                // Default rendering
                Object.keys(item).forEach((key, i) => {{
                    if (i < columnHeaders.length) {{
                        cardContent += '<div class=""card-row"">';
                        cardContent += '<div class=""card-label"">' + (columnHeaders[i] || key) + '</div>';
                        cardContent += '<div class=""card-value"">' + (item[key] ?? '') + '</div>';
                        cardContent += '</div>';
                    }}
                }});
            }}

            card.innerHTML = cardContent;
            cardsContainer.appendChild(card);
        }});
    
    }}

    // Render pagination - Format: 1 ... current ... last
    function renderPagination(total, totalPages) {{
        const container = document.getElementById(id + '-pagination');
        container.innerHTML = '';

        if (totalPages <= 1) return;

        // Previous button
        const prevLi = document.createElement('li');
        prevLi.className = 'page-item' + (currentPage === 1 ? ' disabled' : '');
        prevLi.innerHTML = '<button class=""page-link"">&lt;</button>';
        prevLi.onclick = () => {{ if (currentPage > 1) {{ currentPage--; fetchData(); }} }};
        container.appendChild(prevLi);

        // Always show first page
        container.appendChild(createPageItem(1));

        // Show ellipsis if current page is far from first
        if (currentPage > 2) {{
            container.appendChild(createEllipsis());
        }}

        // Show current page (if not first or last)
        if (currentPage !== 1 && currentPage !== totalPages) {{
            container.appendChild(createPageItem(currentPage));
        }}

        // Show ellipsis if current page is far from last
        if (currentPage < totalPages - 1) {{
            container.appendChild(createEllipsis());
        }}

        // Always show last page (if more than 1 page exists)
        if (totalPages > 1) {{
            container.appendChild(createPageItem(totalPages));
        }}

        // Next button
        const nextLi = document.createElement('li');
        nextLi.className = 'page-item' + (currentPage === totalPages ? ' disabled' : '');
        nextLi.innerHTML = '<button class=""page-link"">&gt;</button>';
        nextLi.onclick = () => {{ if (currentPage < totalPages) {{ currentPage++; fetchData(); }} }};
        container.appendChild(nextLi);
    }}

    function createPageItem(page) {{
        const li = document.createElement('li');
        li.className = 'page-item' + (page === currentPage ? ' active' : '');
        li.innerHTML = '<button class=""page-link"">' + page + '</button>';
        li.onclick = () => {{ currentPage = page; fetchData(); }};
        return li;
    }}

    function createEllipsis() {{
        const li = document.createElement('li');
        li.className = 'page-item disabled';
        li.innerHTML = '<span class=""page-link"">...</span>';
        return li;
    }}

    // Update info text
    function updateInfo(result) {{
        const info = document.getElementById(id + '-info');
        if (result.totalCount === 0) {{
            info.textContent = 'No records found';
        }} else {{
            const start = (result.page - 1) * result.pageSize + 1;
            const end = Math.min(result.page * result.pageSize, result.totalCount);
            info.textContent = 'Showing ' + start + '-' + end + ' of ' + result.totalCount;
        }}
    }}

    // Reload with new params (replaces baseParams)
    window.{Id}_reload = function(newParams) {{
        if (newParams) {{
            Object.keys(baseParams).forEach(key => delete baseParams[key]);
            Object.assign(baseParams, newParams);
        }}
        currentPage = 1;
        fetchData();
    }};

    // Sort by column
    window.{Id}_sort = function(field) {{
        if (sortCol === field) {{
            sortDir = sortDir === 'asc' ? 'desc' : 'asc';
        }} else {{
            sortCol = field;
            sortDir = 'asc';
        }}
        currentPage = 1;
        fetchData();
    }};

    // Update sort icons
    function updateSortIcons() {{
        document.querySelectorAll('#' + id + ' .sort-icon').forEach(icon => {{
            const field = icon.dataset.field;
            if (field === sortCol) {{
                icon.className = sortDir === 'asc'
                    ? 'bi bi-caret-up-fill fs06 text-dark sort-icon'
                    : 'bi bi-caret-down-fill fs06 text-dark sort-icon';
            }} else {{
                icon.className = 'bi bi-caret-down-fill fs06 text-body-tertiary sort-icon';
            }}
        }});
    }}

    // Start
    if (document.readyState === 'loading') {{
        document.addEventListener('DOMContentLoaded', init);
    }} else {{
        init();
    }}
}})();
</script>


<style>
.fs06 {{ font-size: 0.6rem; }}
#{Id} th, #{Id} td {{ vertical-align: middle; text-align: center; }}
#{Id} thead th {{ background-color: #f8f9fa; font-weight: 600; font-size: 0.9rem; }}
#{Id} tbody td {{ font-size: 0.875rem; }}
#{Id} tbody tr:hover {{ background-color: #f1f3f5; }}

/* Card styles */
.data-card {{ background: #fff; border: 1px solid #dee2e6; border-radius: 8px; padding: 1rem; margin-bottom: 1rem; box-shadow: 0 2px 4px rgba(0,0,0,0.05); }}
.data-card:hover {{ box-shadow: 0 4px 8px rgba(0,0,0,0.1); }}
.card-row {{ display: flex; justify-content: space-between; align-items: center; padding: 0.5rem 0; border-bottom: 1px solid #f0f0f0; }}
.card-row:last-child {{ border-bottom: none; }}
.card-label {{ font-weight: 600; font-size: 0.875rem; color: #495057; flex: 0 0 40%; }}
.card-value {{ font-size: 0.875rem; color: #212529; flex: 1; text-align: right; }}

/* Default: Show table, hide cards on desktop */
#{Id}-wrapper .table-view {{ display: block; }}
#{Id}-wrapper .card-view {{ display: none; }}

/* Card styles - MATCHING DataTableTagHelper */
.card-view {{ display: none; }}
.data-card {{ background: #fff; border: 1px solid #dee2e6; border-radius: 8px; padding: 1rem; margin-bottom: 1rem; box-shadow: 0 2px 4px rgba(0,0,0,0.05); }}
.data-card:hover {{ box-shadow: 0 4px 8px rgba(0,0,0,0.1); }}
.card-row {{ display: flex; justify-content: space-between; align-items: center; padding: 0.5rem 0; border-bottom: 1px solid #f0f0f0; }}
.card-row:last-child {{ border-bottom: none; }}
.card-label {{ font-weight: 600; font-size: 0.875rem; color: #495057; flex: 0 0 40%; }}
.card-value {{ font-size: 0.875rem; color: #212529; flex: 1; text-align: right; }}

/* Responsive behavior - MATCHING DataTableTagHelper */
@media (max-width: 768px) {{
    #{{Id}}-wrapper > .table-view {{ display: none !important; }}
    #{{Id}}-wrapper > .card-view {{ display: block !important; }}
}}
@media (min-width: 769px) {{
    #{{Id}}-wrapper > .table-view {{ display: block !important; }}
    #{{Id}}-wrapper > .card-view {{ display: none !important; }}
}}
</style>";
        }
    }
}