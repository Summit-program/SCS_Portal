using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public class RetroStatRow
    {
        public string label { get; set; } = "";
        public int count { get; set; }
    }

    public class RetroDetailRow
    {
        public int visitor_request_id { get; set; }
        public string dept_code { get; set; } = "";
        public string requester { get; set; } = "";
        public string company { get; set; } = "";
        public string visit_date { get; set; } = "";
        public string submit_date { get; set; } = "";
        public string status { get; set; } = "";
    }

    public class RetroactiveStatsResult
    {
        public bool success { get; set; } = true;
        public int total { get; set; }
        public List<RetroStatRow> byDept { get; set; } = new();
        public List<RetroStatRow> byRequester { get; set; } = new();
        public List<RetroStatRow> byMonth { get; set; } = new();
        public List<RetroDetailRow> detail { get; set; } = new();
    }

    public partial class VisitorRequestService
    {
        // BR-T4 — retroactive (backdated) request stats: requests whose visit_date is BEFORE the submit date.
        // Filtered by visit_date range; summarised per dept / requester / month + a detail list, for HR feedback.
        public RetroactiveStatsResult GetRetroactiveStats(string? dateFrom, string? dateTo)
        {
            var q = _s1context.TrnVisitorRequest.AsNoTracking();
            if (DateOnly.TryParse(dateFrom, out var df)) q = q.Where(r => r.visitor_request_visit_date >= df);
            if (DateOnly.TryParse(dateTo, out var dt)) q = q.Where(r => r.visitor_request_visit_date <= dt);

            // backdated compare needs the date part of created_date -> evaluate in memory
            var rows = q.Select(r => new
            {
                r.visitor_request_id,
                r.visitor_request_dept_code,
                r.visitor_request_name,
                r.visitor_request_company,
                r.visitor_request_visit_date,
                r.created_date,
                r.visitor_request_status
            })
            .ToList()
            .Where(r => r.visitor_request_visit_date < DateOnly.FromDateTime(r.created_date))
            .ToList();

            return new RetroactiveStatsResult
            {
                total = rows.Count,
                byDept = rows.GroupBy(r => r.visitor_request_dept_code)
                    .Select(g => new RetroStatRow { label = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count).ThenBy(x => x.label).ToList(),
                byRequester = rows.GroupBy(r => r.visitor_request_name)
                    .Select(g => new RetroStatRow { label = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count).ThenBy(x => x.label).ToList(),
                byMonth = rows.GroupBy(r => r.visitor_request_visit_date.ToString("yyyy-MM"))
                    .Select(g => new RetroStatRow { label = g.Key, count = g.Count() })
                    .OrderBy(x => x.label).ToList(),
                detail = rows.OrderByDescending(r => r.visitor_request_visit_date)
                    .Select(r => new RetroDetailRow
                    {
                        visitor_request_id = r.visitor_request_id,
                        dept_code   = r.visitor_request_dept_code,
                        requester   = r.visitor_request_name,
                        company     = r.visitor_request_company,
                        visit_date  = FormatDate(r.visitor_request_visit_date),
                        submit_date = FormatDate(r.created_date),
                        status      = r.visitor_request_status
                    }).ToList()
            };
        }
    }
}
