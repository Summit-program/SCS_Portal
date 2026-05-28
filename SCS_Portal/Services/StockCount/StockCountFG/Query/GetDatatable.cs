using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public class StockCountFGDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public int? tag { get; set; }
        public string? defaultCode { get; set; }
        public string? partName { get; set; }
        public string? location { get; set; }
        public string? lot { get; set; }
        public string? createdBy { get; set; }
        public string? dept { get; set; }
        public string? dateFrom { get; set; }
        public string? dateTo { get; set; }
    }

    public class StockCountFGRow
    {
        public int stock_count_id { get; set; }
        public int? stock_count_tag { get; set; }
        public string? stock_count_default_code { get; set; }
        public string? stock_count_part_name { get; set; }
        public string? stock_count_location { get; set; }
        public string? stock_count_lot { get; set; }
        public int? stock_count_qty { get; set; }
        public int? stock_count_box_qty { get; set; }
        public string? stock_count_package_type { get; set; }
        public string? stock_count_size { get; set; }
        public string? stock_count_color { get; set; }
        public int? stock_count_leftover { get; set; }
        public string? stock_count_remark { get; set; }
        public string dept { get; set; } = "";
        public string? created_by { get; set; }
        public string created_date { get; set; } = "";
        public string created_date_raw { get; set; } = "";
    }

    public class StockCountFGDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<StockCountFGRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class StockCountFGService
    {
        public StockCountFGDatatableResponse GetDatatable(StockCountFGDatatableParams p)
        {
            var query = _s1context.TrnStockCount.AsNoTracking();

            if (p.tag.HasValue)
                query = query.Where(r => r.stock_count_tag == p.tag.Value);
            if (!string.IsNullOrWhiteSpace(p.defaultCode))
                query = query.Where(r => r.stock_count_default_code != null && r.stock_count_default_code.Contains(p.defaultCode));
            if (!string.IsNullOrWhiteSpace(p.partName))
                query = query.Where(r => r.stock_count_part_name != null && r.stock_count_part_name.Contains(p.partName));
            if (!string.IsNullOrWhiteSpace(p.location))
                query = query.Where(r => r.stock_count_location != null && r.stock_count_location.Contains(p.location));
            if (!string.IsNullOrWhiteSpace(p.lot))
                query = query.Where(r => r.stock_count_lot != null && r.stock_count_lot.Contains(p.lot));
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

            var result  = _dataTableService.Query(query, p.page, p.pageSize, p.sortCol ?? "stock_count_id", p.sortDir ?? "desc");
            var deptMap = _employeeLookup.GetDeptMap();

            return new StockCountFGDatatableResponse
            {
                data = result.Data.Select(r => new StockCountFGRow
                {
                    stock_count_id           = r.stock_count_id,
                    stock_count_tag          = r.stock_count_tag,
                    stock_count_default_code = r.stock_count_default_code,
                    stock_count_part_name    = r.stock_count_part_name,
                    stock_count_location     = r.stock_count_location,
                    stock_count_lot          = r.stock_count_lot,
                    stock_count_qty          = r.stock_count_qty,
                    stock_count_box_qty      = r.stock_count_box_qty,
                    stock_count_package_type = r.stock_count_package_type,
                    stock_count_size         = r.stock_count_size,
                    stock_count_color        = r.stock_count_color,
                    stock_count_leftover     = r.stock_count_leftover,
                    stock_count_remark       = r.stock_count_remark,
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
