using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public class ClosureDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public string? jobStatus { get; set; }   // closure pages: open / closed  ·  MyVisitor: '' / open / closed (job filter)
        public string? status { get; set; }       // MyVisitor: approval-status tab (pending / approved / rejected / cancelled)
        public string? search { get; set; }
        public string? myPersonName { get; set; }  // when set, restrict to rows where this user is the responsible person (MyVisitor)
        public string? dateFrom { get; set; }      // visit_date >= dateFrom (SHE date filter)
        public string? dateTo { get; set; }        // visit_date <= dateTo   (SHE date filter)
        public bool myRequests { get; set; }       // MyVisitor: show all my statuses (active/history), not approved-only
        public bool safetyView { get; set; }        // SHE page: open/closed keyed off safety_closed, not job_status
    }

    public class ClosureRow
    {
        public int visitor_request_id { get; set; }
        public string dept_code { get; set; } = "";
        public string company { get; set; } = "";
        public string purpose { get; set; } = "";
        public string visit_date { get; set; } = "";
        public string time { get; set; } = "";
        public string responsible_person { get; set; } = "";
        public int num_people { get; set; }
        public string arrival_status { get; set; } = "pending";
        public bool safety_related { get; set; }
        public bool safety_closed { get; set; }
        public bool has_material { get; set; }
        public bool material_returned_closed { get; set; }
        public bool material_ok { get; set; }   // material fully handled: out returned+closed AND every in-item checked
        public string? close_outcome { get; set; }
        public bool job_closed { get; set; }
        public string status { get; set; } = "";
        public string? approved_by { get; set; }
        public string? approved_date { get; set; }
        public string? reject_reason { get; set; }
    }

    public class ClosureDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<ClosureRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class VisitorRequestService
    {
        public ClosureDatatableResponse GetClosureDatatable(ClosureDatatableParams p)
        {
            var query = _s1context.TrnVisitorRequest.AsNoTracking();

            if (p.myRequests)
            {
                // MyVisitor: the requester's own requests, filtered by approval-status tab
                // and an optional job open/closed filter.
                if (!string.IsNullOrWhiteSpace(p.status))
                    query = query.Where(r => r.visitor_request_status == p.status);

                var jobFilter = (p.jobStatus ?? "").Trim().ToLowerInvariant();
                if (jobFilter == "open")
                    query = query.Where(r => !r.visitor_request_job_status);
                else if (jobFilter == "closed")
                    query = query.Where(r => r.visitor_request_job_status);
            }
            else
            {
                // Closure / SHE pages: a job exists only once approved.
                query = query.Where(r => r.visitor_request_status == "approved");
                var jobStatus = (p.jobStatus ?? "open").Trim().ToLowerInvariant();
                if (p.safetyView)
                {
                    // SHE page: "closed" means the SAFETY part is closed, not the whole job.
                    if (jobStatus == "closed")
                        query = query.Where(r => r.visitor_request_safety_closed);
                    else
                        query = query.Where(r => !r.visitor_request_safety_closed);
                }
                else if (jobStatus == "closed")
                    query = query.Where(r => r.visitor_request_job_status);
                else
                    query = query.Where(r => !r.visitor_request_job_status);
            }

            // MyVisitor shows the logged-in user's requests as EITHER the creator or the responsible
            // person, so both can see and close the same transaction. (The badge/reminder for closing,
            // MyVisitorOpen, is intentionally narrower — responsible person only.)
            if (!string.IsNullOrWhiteSpace(p.myPersonName))
                query = query.Where(r => r.visitor_request_responsible_person == p.myPersonName
                                      || r.created_by == p.myPersonName);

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

            var result = _dataTableService.Query(query, p.page, p.pageSize,
                p.sortCol ?? "visitor_request_visit_date", p.sortDir ?? "desc");

            // Material direction/check state for this page, in one query (out uses the request-level
            // returned flag; in uses each item's out_status set by the requester's incoming check).
            var pageIds = result.Data.Select(r => r.visitor_request_id).ToList();
            var matByReq = _s1context.TrnVisitorMaterial
                .Where(m => pageIds.Contains(m.visitor_request_id))
                .Select(m => new { m.visitor_request_id, dir = m.visitor_material_direction, st = m.visitor_material_out_status })
                .ToList()
                .GroupBy(m => m.visitor_request_id)
                .ToDictionary(g => g.Key, g => g.ToList());

            return new ClosureDatatableResponse
            {
                data = result.Data.Select(r =>
                {
                    var mats   = matByReq.GetValueOrDefault(r.visitor_request_id) ?? new();
                    bool hasOut = mats.Any(m => m.dir == "out");
                    bool hasIn  = mats.Any(m => m.dir == "in");
                    bool outOk  = !hasOut || r.visitor_request_material_returned_closed;
                    bool inOk   = !hasIn  || mats.Where(m => m.dir == "in").All(m => !string.IsNullOrEmpty(m.st));
                    bool matOk  = !r.visitor_request_has_material_takeout || (outOk && inOk);
                    return new ClosureRow
                    {
                    visitor_request_id = r.visitor_request_id,
                    dept_code          = r.visitor_request_dept_code,
                    company            = r.visitor_request_company,
                    purpose            = r.visitor_request_purpose ?? "",
                    visit_date         = FormatDate(r.visitor_request_visit_date),
                    time               = r.visitor_request_time_in.ToString(@"hh\:mm") + " - " + r.visitor_request_time_out.ToString(@"hh\:mm"),
                    responsible_person = r.visitor_request_responsible_person,
                    num_people         = r.visitor_request_num_people,
                    arrival_status     = string.IsNullOrEmpty(r.visitor_request_arrival_status) ? "pending" : r.visitor_request_arrival_status,
                    safety_related     = r.visitor_request_safety_related,
                    safety_closed      = r.visitor_request_safety_closed,
                    has_material       = r.visitor_request_has_material_takeout,
                    material_returned_closed = r.visitor_request_material_returned_closed,
                    material_ok        = matOk,
                    close_outcome      = r.visitor_request_close_outcome,
                    job_closed         = r.visitor_request_job_status,
                    status             = r.visitor_request_status,
                    approved_by        = r.visitor_request_approved_by,
                    approved_date      = r.visitor_request_approved_datetime.HasValue
                        ? r.visitor_request_approved_datetime.Value.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                        : null,
                    reject_reason      = r.visitor_request_reject_reason
                    };
                }).ToList(),
                TotalCount = result.TotalCount,
                TotalPages = result.TotalPages,
                Page       = result.Page,
                PageSize   = result.PageSize
            };
        }
    }
}
