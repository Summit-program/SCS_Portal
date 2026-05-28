using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public class StockCountWipDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public int? tag { get; set; }
        public string? item { get; set; }
        public string? lot { get; set; }
        public string? mo { get; set; }
        public string? createdBy { get; set; }
        public string? dept { get; set; }
        public string? dateFrom { get; set; }
        public string? dateTo { get; set; }
    }

    public class StockCountWipRow
    {
        public int stock_count_wip_id { get; set; }
        public int stock_count_wip_tag { get; set; }
        public string stock_count_wip_item { get; set; } = "";
        public int stock_count_wip_qty { get; set; }
        public string stock_count_wip_lot { get; set; } = "";
        public string? stock_count_wip_mo { get; set; }
        public string? stock_count_wip_remark { get; set; }
        public string dept { get; set; } = "";
        public string? created_by { get; set; }
        public string created_date { get; set; } = "";
        public string created_date_raw { get; set; } = "";
    }

    public class StockCountWipDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<StockCountWipRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class StockCountWipService
    {
        public StockCountWipDatatableResponse GetDatatable(StockCountWipDatatableParams p)
        {
            var query = _s1context.TrnStockCountWip.AsNoTracking();

            if (p.tag.HasValue)
                query = query.Where(r => r.stock_count_wip_tag == p.tag.Value);
            if (!string.IsNullOrWhiteSpace(p.item))
                query = query.Where(r => r.stock_count_wip_item.Contains(p.item));
            if (!string.IsNullOrWhiteSpace(p.lot))
                query = query.Where(r => r.stock_count_wip_lot.Contains(p.lot));
            if (!string.IsNullOrWhiteSpace(p.mo))
                query = query.Where(r => r.stock_count_wip_mo != null && r.stock_count_wip_mo.Contains(p.mo));
            if (!string.IsNullOrWhiteSpace(p.createdBy))
                query = query.Where(r => r.created_by != null && r.created_by.Contains(p.createdBy));
            if (!string.IsNullOrWhiteSpace(p.dept))
            {
                var names = _employeeLookup.GetDeptMap().Where(kv => kv.Value.Contains(p.dept)).Select(kv => kv.Key).ToList();
                query = query.Where(r => r.created_by != null && names.Contains(r.created_by));
            }
            if (!string.IsNullOrWhiteSpace(p.dateFrom) && DateTime.TryParse(p.dateFrom, out var fromDate))
                query = query.Where(r => r.created_date >= fromDate);
            if (!string.IsNullOrWhiteSpace(p.dateTo) && DateTime.TryParse(p.dateTo, out var toDate))
                query = query.Where(r => r.created_date < toDate.AddDays(1));

            var result  = _dataTableService.Query(query, p.page, p.pageSize, p.sortCol ?? "stock_count_wip_id", p.sortDir ?? "desc");
            var deptMap = _employeeLookup.GetDeptMap();

            return new StockCountWipDatatableResponse
            {
                data = result.Data.Select(r => new StockCountWipRow
                {
                    stock_count_wip_id     = r.stock_count_wip_id,
                    stock_count_wip_tag    = r.stock_count_wip_tag,
                    stock_count_wip_item   = r.stock_count_wip_item,
                    stock_count_wip_qty    = r.stock_count_wip_qty,
                    stock_count_wip_lot    = r.stock_count_wip_lot,
                    stock_count_wip_mo     = r.stock_count_wip_mo,
                    stock_count_wip_remark = r.stock_count_wip_remark,
                    dept             = r.created_by != null && deptMap.TryGetValue(r.created_by, out var d) ? d : "",
                    created_by       = r.created_by,
                    created_date     = r.created_date.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    created_date_raw = r.created_date.ToString("yyyy-MM-dd HH:mm:ss")
                }).ToList(),
                TotalCount = result.TotalCount,
                TotalPages = result.TotalPages,
                Page       = result.Page,
                PageSize   = result.PageSize
            };
        }
    }
}
