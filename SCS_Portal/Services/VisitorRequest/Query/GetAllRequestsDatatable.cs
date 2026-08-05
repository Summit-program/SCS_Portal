using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Services.VisitorRequest
{
    // Program-Administrator "All Requests" overview: every request across ALL approval statuses
    // (not locked to "approved" like the closure/gate pages), with the full job lifecycle surfaced.
    public class AllRequestsDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public string? status { get; set; }    // approval status filter (all when empty)
        public string? jobStatus { get; set; }  // job lifecycle: open / closed (all when empty)
        public string? dept { get; set; }       // stripped dept code (e.g. "TL")
        public string? dateFrom { get; set; }    // visit_date >= dateFrom
        public string? dateTo { get; set; }      // visit_date <= dateTo
        public string? search { get; set; }      // company / dept / responsible free-text
    }

    public class AllRequestRow
    {
        public int visitor_request_id { get; set; }
        public string dept_code { get; set; } = "";
        public string company { get; set; } = "";
        public string purpose { get; set; } = "";
        public string visit_date { get; set; } = "";
        public string time_range { get; set; } = "";
        public string responsible_person { get; set; } = "";
        public string requester_name { get; set; } = "";
        public int num_people { get; set; }

        // Approval lifecycle
        public string status { get; set; } = "";        // pending / approved / rejected / cancelled
        public string? approved_by { get; set; }

        // Job lifecycle (meaningful once approved)
        public string arrival_status { get; set; } = "pending";  // pending / arrived / no_show
        public bool safety_related { get; set; }
        public bool safety_closed { get; set; }
        public bool has_material { get; set; }
        public bool material_ok { get; set; }            // fully handled (out returned+closed AND every in-item checked)
        public bool job_closed { get; set; }
        public string? close_outcome { get; set; }       // as_scheduled / partial / cancelled
    }

    public class AllRequestsDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<AllRequestRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class VisitorRequestService
    {
        public AllRequestsDatatableResponse GetAllRequestsDatatable(AllRequestsDatatableParams p)
        {
            var query = ApplyAllRequestsFilters(_s1context.TrnVisitorRequest.AsNoTracking(), p);

            var result = _dataTableService.Query(query, p.page, p.pageSize,
                p.sortCol ?? "visitor_request_visit_date", p.sortDir ?? "desc");

            // Material direction/check state for this page, in one query (same rule as the closure page:
            // out uses the request-level returned flag; in uses each item's out_status).
            var pageIds = result.Data.Select(r => r.visitor_request_id).ToList();
            var matByReq = _s1context.TrnVisitorMaterial
                .Where(m => pageIds.Contains(m.visitor_request_id))
                .Select(m => new { m.visitor_request_id, dir = m.visitor_material_direction, st = m.visitor_material_out_status })
                .ToList()
                .GroupBy(m => m.visitor_request_id)
                .ToDictionary(g => g.Key, g => g.ToList());

            return new AllRequestsDatatableResponse
            {
                data = result.Data.Select(r =>
                {
                    var mats   = matByReq.GetValueOrDefault(r.visitor_request_id) ?? new();
                    bool hasOut = mats.Any(m => m.dir == "out");
                    bool hasIn  = mats.Any(m => m.dir == "in");
                    bool outOk  = !hasOut || r.visitor_request_material_returned_closed;
                    bool inOk   = !hasIn  || mats.Where(m => m.dir == "in").All(m => !string.IsNullOrEmpty(m.st));
                    bool matOk  = !r.visitor_request_has_material_takeout || (outOk && inOk);
                    return new AllRequestRow
                    {
                        visitor_request_id = r.visitor_request_id,
                        dept_code          = r.visitor_request_dept_code,
                        company            = r.visitor_request_company,
                        purpose            = r.visitor_request_purpose ?? "",
                        visit_date         = FormatDate(r.visitor_request_visit_date),
                        time_range         = $"{FormatTime(r.visitor_request_time_in)} - {FormatTime(r.visitor_request_time_out)}",
                        responsible_person = r.visitor_request_responsible_person,
                        requester_name     = r.visitor_request_name,
                        num_people         = r.visitor_request_num_people,
                        status             = r.visitor_request_status,
                        approved_by        = r.visitor_request_approved_by,
                        arrival_status     = string.IsNullOrEmpty(r.visitor_request_arrival_status) ? "pending" : r.visitor_request_arrival_status,
                        safety_related     = r.visitor_request_safety_related,
                        safety_closed      = r.visitor_request_safety_closed,
                        has_material       = r.visitor_request_has_material_takeout,
                        material_ok        = matOk,
                        job_closed         = r.visitor_request_job_status,
                        close_outcome      = r.visitor_request_close_outcome
                    };
                }).ToList(),
                TotalCount = result.TotalCount,
                TotalPages = result.TotalPages,
                Page       = result.Page,
                PageSize   = result.PageSize
            };
        }

        // Shared filter logic for the All Requests view + its Excel export, so both stay identical.
        private static IQueryable<TrnVisitorRequestModel> ApplyAllRequestsFilters(
            IQueryable<TrnVisitorRequestModel> query, AllRequestsDatatableParams p)
        {
            if (!string.IsNullOrWhiteSpace(p.status))
                query = query.Where(r => r.visitor_request_status == p.status);
            var jobFilter = (p.jobStatus ?? "").Trim().ToLowerInvariant();
            // A job exists only once approved, so open/closed apply to approved requests only —
            // this keeps cancelled/rejected out of BOTH the Open and Closed buckets.
            if (jobFilter == "open")
                query = query.Where(r => r.visitor_request_status == "approved" && !r.visitor_request_job_status);
            else if (jobFilter == "closed")
                query = query.Where(r => r.visitor_request_status == "approved" && r.visitor_request_job_status);
            if (!string.IsNullOrWhiteSpace(p.dept))
                query = query.Where(r => r.visitor_request_dept_code == p.dept);
            if (DateOnly.TryParse(p.dateFrom, out var df))
                query = query.Where(r => r.visitor_request_visit_date >= df);
            if (DateOnly.TryParse(p.dateTo, out var dt))
                query = query.Where(r => r.visitor_request_visit_date <= dt);
            if (!string.IsNullOrWhiteSpace(p.search))
            {
                var s = p.search.Trim();
                query = query.Where(r => r.visitor_request_company.Contains(s)
                                      || r.visitor_request_dept_code.Contains(s)
                                      || r.visitor_request_responsible_person.Contains(s));
            }
            return query;
        }

        // Department dropdown source: distinct stripped codes from Tiger PNM_Dept (shared with the create page).
        public List<string> GetDeptCodes() =>
            _tigercontext.PNM_Dept.AsNoTracking()
                .Where(d => d.deptCode != null)
                .Select(d => d.deptCode!)
                .ToList()
                .Select(StripDeptCode)
                .Where(c => c.Length > 0)
                .Distinct()
                .OrderBy(c => c)
                .ToList();
    }
}
