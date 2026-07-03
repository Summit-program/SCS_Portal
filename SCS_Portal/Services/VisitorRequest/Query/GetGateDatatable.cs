using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public class GateDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public string? arrivalStatus { get; set; }   // pending / arrived / no_show
        public DateTime? date { get; set; }           // legacy single-day (fallback only)
        public string? dateFrom { get; set; }         // visit_date >= dateFrom
        public string? dateTo { get; set; }           // visit_date <= dateTo
    }

    public class GateRow
    {
        public int visitor_request_id { get; set; }
        public string dept_code { get; set; } = "";
        public string company { get; set; } = "";
        public string purpose { get; set; } = "";
        public string visit_date { get; set; } = "";
        public string time_range { get; set; } = "";
        public string responsible_person { get; set; } = "";
        public int num_people { get; set; }
        public bool has_material { get; set; }
        public string arrival_status { get; set; } = "pending";
        public string? material_gate_status { get; set; }
    }

    public class GateDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<GateRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class VisitorRequestService
    {
        public GateDatatableResponse GetGateDatatable(GateDatatableParams p)
        {
            // Security only ever acts on approved visitors.
            var query = _s1context.TrnVisitorRequest.AsNoTracking()
                .Where(r => r.visitor_request_status == "approved");

            bool hasFrom = DateOnly.TryParse(p.dateFrom, out var from);
            bool hasTo   = DateOnly.TryParse(p.dateTo, out var to);
            if (hasFrom) query = query.Where(r => r.visitor_request_visit_date >= from);
            if (hasTo)   query = query.Where(r => r.visitor_request_visit_date <= to);
            if (!hasFrom && !hasTo)
            {
                var date = DateOnly.FromDateTime(p.date?.Date ?? DateTime.Today);
                query = query.Where(r => r.visitor_request_visit_date == date);
            }

            if (!string.IsNullOrWhiteSpace(p.arrivalStatus))
            {
                if (p.arrivalStatus == "pending")
                    query = query.Where(r => r.visitor_request_arrival_status == null || r.visitor_request_arrival_status == "pending");
                else
                    query = query.Where(r => r.visitor_request_arrival_status == p.arrivalStatus);
            }

            var result = _dataTableService.Query(query, p.page, p.pageSize, p.sortCol ?? "visitor_request_time_in", p.sortDir ?? "asc");

            return new GateDatatableResponse
            {
                data = result.Data.Select(r => new GateRow
                {
                    visitor_request_id = r.visitor_request_id,
                    dept_code          = r.visitor_request_dept_code,
                    company            = r.visitor_request_company,
                    purpose            = r.visitor_request_purpose ?? "",
                    visit_date         = FormatDate(r.visitor_request_visit_date),
                    time_range         = $"{FormatTime(r.visitor_request_time_in)} - {FormatTime(r.visitor_request_time_out)}",
                    responsible_person = r.visitor_request_responsible_person,
                    num_people         = r.visitor_request_num_people,
                    has_material       = r.visitor_request_has_material_takeout,
                    arrival_status     = string.IsNullOrEmpty(r.visitor_request_arrival_status) ? "pending" : r.visitor_request_arrival_status,
                    material_gate_status = r.visitor_request_material_gate_status
                }).ToList(),
                TotalCount = result.TotalCount,
                TotalPages = result.TotalPages,
                Page       = result.Page,
                PageSize   = result.PageSize
            };
        }
    }
}
