using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using CI = System.Globalization.CultureInfo;

namespace SCS_Portal.Services.VisitorRequest
{
    // A KPI tile: current-period value + previous-period value (for the ▲/▼ MoM delta).
    public class DashMetric
    {
        public double current { get; set; }
        public double previous { get; set; }
        public bool isPercent { get; set; }
        // null delta = "no basis to compare" (previous was 0)
        public double? deltaPct => previous == 0 ? (double?)null : Math.Round((current - previous) / previous * 100, 1);
    }

    public class DashMonthPoint { public string label { get; set; } = ""; public int requests { get; set; } public int visitors { get; set; } }
    public class DashLabelCount { public string label { get; set; } = ""; public int count { get; set; } }

    public class VisitorDashboardResult
    {
        public string rangeFrom { get; set; } = "";   // ISO yyyy-MM-dd (for the picker)
        public string rangeTo { get; set; } = "";
        public string periodLabel { get; set; } = "";

        public DashMetric totalRequests { get; set; } = new();
        public DashMetric totalVisitors { get; set; } = new();
        public DashMetric approvalRate { get; set; } = new();       // %
        public DashMetric urgentSameDay { get; set; } = new();
        public DashMetric retroactive { get; set; } = new();
        public DashMetric noShows { get; set; } = new();
        public DashMetric jobCompletion { get; set; } = new();      // %
        public DashMetric materialMovements { get; set; } = new();

        public List<DashMonthPoint> trend { get; set; } = new();               // daily, across the selected range
        public Dictionary<string, int> statusBreakdown { get; set; } = new();  // pending/approved/rejected/cancelled
        public List<DashLabelCount> topDepartments { get; set; } = new();      // by visitors
        public List<DashLabelCount> topCompanies { get; set; } = new();        // by visits
        public List<int> byWeekday { get; set; } = new();                      // Mon..Sun (7)
        public Dictionary<string, int> timingMix { get; set; } = new();        // normal/urgent_same_day/retroactive
    }

    public partial class VisitorRequestService
    {
        private sealed class DashRow
        {
            public DateOnly date { get; set; }
            public string status { get; set; } = "";
            public int people { get; set; }
            public string dept { get; set; } = "";
            public string company { get; set; } = "";
            public string? timing { get; set; }
            public string? arrival { get; set; }
            public bool jobClosed { get; set; }
            public bool hasMat { get; set; }
        }

        private List<DashRow> FetchDashRows(DateOnly from, DateOnly to) =>
            _s1context.TrnVisitorRequest.AsNoTracking()
                .Where(r => r.visitor_request_visit_date >= from && r.visitor_request_visit_date <= to)
                .Select(r => new DashRow
                {
                    date = r.visitor_request_visit_date,
                    status = r.visitor_request_status,
                    people = r.visitor_request_num_people,
                    dept = r.visitor_request_dept_code,
                    company = r.visitor_request_company,
                    timing = r.visitor_request_timing_type,
                    arrival = r.visitor_request_arrival_status,
                    jobClosed = r.visitor_request_job_status,
                    hasMat = r.visitor_request_has_material_takeout
                })
                .ToList();

        public VisitorDashboardResult GetDashboard(string? from, string? to)
        {
            // Resolve the selected range — default = current month to date.
            if (!DateOnly.TryParse(from, out var rFrom) || !DateOnly.TryParse(to, out var rTo))
            {
                var now = DateOnly.FromDateTime(DateTimeHelper.NowUnspecified);
                rTo = now;
                rFrom = new DateOnly(now.Year, now.Month, 1);
            }
            if (rTo < rFrom) (rFrom, rTo) = (rTo, rFrom);

            // Previous comparable period = same span shifted back one month (month-over-month).
            var pFrom = rFrom.AddMonths(-1);
            var pTo = rTo.AddMonths(-1);

            var cur = FetchDashRows(rFrom, rTo);
            var prev = FetchDashRows(pFrom, pTo);

            static DashMetric M(double c, double p) => new() { current = c, previous = p };
            static DashMetric P(double c, double p) => new() { current = c, previous = p, isPercent = true };

            static double ApprovalRate(List<DashRow> x)
            {
                var decided = x.Count(r => r.status == "approved" || r.status == "rejected");
                return decided == 0 ? 0 : Math.Round(x.Count(r => r.status == "approved") * 100.0 / decided, 1);
            }
            static double JobCompletion(List<DashRow> x)
            {
                var approved = x.Count(r => r.status == "approved");
                return approved == 0 ? 0 : Math.Round(x.Count(r => r.status == "approved" && r.jobClosed) * 100.0 / approved, 1);
            }

            // Status breakdown — always show the 4 canonical statuses.
            var statuses = new[] { "pending", "approved", "rejected", "cancelled" };
            var statusMap = statuses.ToDictionary(s => s, s => cur.Count(r => r.status == s));

            // Timing mix — only meaningful for classified (approved) requests.
            var timings = new[] { "normal", "urgent_same_day", "retroactive" };
            var timingMap = timings.ToDictionary(t => t, t => cur.Count(r => r.timing == t));

            // By weekday, Mon..Sun.
            var weekOrder = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
            var byWeekday = weekOrder.Select(d => cur.Count(r => r.date.DayOfWeek == d)).ToList();

            // Daily trend across the SELECTED range, built from the same rows as the KPI tiles.
            var byDate = cur.GroupBy(r => r.date)
                .ToDictionary(g => g.Key, g => new { req = g.Count(), vis = g.Sum(r => r.people) });
            var trend = new List<DashMonthPoint>();
            for (var d = rFrom; d <= rTo; d = d.AddDays(1))
            {
                byDate.TryGetValue(d, out var v);
                trend.Add(new DashMonthPoint
                {
                    label = d.ToString("dd MMM", CI.InvariantCulture),
                    requests = v?.req ?? 0,
                    visitors = v?.vis ?? 0
                });
            }

            return new VisitorDashboardResult
            {
                rangeFrom = rFrom.ToString("yyyy-MM-dd"),
                rangeTo = rTo.ToString("yyyy-MM-dd"),
                periodLabel = $"{rFrom.ToString("dd MMM yyyy", CI.InvariantCulture)} – {rTo.ToString("dd MMM yyyy", CI.InvariantCulture)}",

                totalRequests     = M(cur.Count, prev.Count),
                totalVisitors     = M(cur.Sum(r => r.people), prev.Sum(r => r.people)),
                approvalRate      = P(ApprovalRate(cur), ApprovalRate(prev)),
                urgentSameDay     = M(cur.Count(r => r.timing == "urgent_same_day"), prev.Count(r => r.timing == "urgent_same_day")),
                retroactive       = M(cur.Count(r => r.timing == "retroactive"), prev.Count(r => r.timing == "retroactive")),
                noShows           = M(cur.Count(r => r.arrival == "no_show"), prev.Count(r => r.arrival == "no_show")),
                jobCompletion     = P(JobCompletion(cur), JobCompletion(prev)),
                materialMovements = M(cur.Count(r => r.hasMat), prev.Count(r => r.hasMat)),

                trend = trend,
                statusBreakdown = statusMap,
                topDepartments = cur.Where(r => !string.IsNullOrWhiteSpace(r.dept))
                    .GroupBy(r => r.dept).Select(g => new DashLabelCount { label = g.Key, count = g.Sum(r => r.people) })
                    .OrderByDescending(x => x.count).Take(8).ToList(),
                topCompanies = cur.Where(r => !string.IsNullOrWhiteSpace(r.company))
                    .GroupBy(r => r.company).Select(g => new DashLabelCount { label = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count).Take(8).ToList(),
                byWeekday = byWeekday,
                timingMix = timingMap
            };
        }
    }
}
