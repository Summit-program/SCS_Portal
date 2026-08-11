using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public class VisitorDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public string? status { get; set; }
        public string? dept { get; set; }
        public string? company { get; set; }
        public DateTime? visitDate { get; set; }
        public string? dateFrom { get; set; }   // visit_date >= dateFrom
        public string? dateTo { get; set; }      // visit_date <= dateTo
        public string? jobStatus { get; set; }   // "open" = job not closed · "closed" = job closed
    }

    public class VisitorRow
    {
        public int visitor_request_id { get; set; }
        public string dept_code { get; set; } = "";
        public string company { get; set; } = "";
        public string purpose { get; set; } = "";
        public string responsible_person { get; set; } = "";
        public string requester_name { get; set; } = "";
        public string visit_date { get; set; } = "";
        public string time_range { get; set; } = "";
        public int num_people { get; set; }
        public string status { get; set; } = "";
        public string? approved_by { get; set; }
        public string? approved_date { get; set; }
        public string created_date { get; set; } = "";
    }

    public class VisitorDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<VisitorRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class VisitorRequestService
    {
        public VisitorDatatableResponse GetDatatable(VisitorDatatableParams p)
        {
            var query = _s1context.TrnVisitorRequest.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(p.status))
                query = query.Where(r => r.visitor_request_status == p.status);
            if (!string.IsNullOrWhiteSpace(p.dept))
                query = query.Where(r => r.visitor_request_dept_code == p.dept);
            if (!string.IsNullOrWhiteSpace(p.company))
                query = query.Where(r => r.visitor_request_company.Contains(p.company));
            if (p.visitDate.HasValue)
            {
                var d = DateOnly.FromDateTime(p.visitDate.Value);
                query = query.Where(r => r.visitor_request_visit_date == d);
            }
            if (DateOnly.TryParse(p.dateFrom, out var dFrom))
                query = query.Where(r => r.visitor_request_visit_date >= dFrom);
            if (DateOnly.TryParse(p.dateTo, out var dTo))
                query = query.Where(r => r.visitor_request_visit_date <= dTo);
            if (p.jobStatus == "open")
                query = query.Where(r => !r.visitor_request_job_status);
            else if (p.jobStatus == "closed")
                query = query.Where(r => r.visitor_request_job_status);

            var result = _dataTableService.Query(query, p.page, p.pageSize, p.sortCol ?? "visitor_request_id", p.sortDir ?? "desc");

            return new VisitorDatatableResponse
            {
                data = result.Data.Select(r => new VisitorRow
                {
                    visitor_request_id = r.visitor_request_id,
                    dept_code          = r.visitor_request_dept_code,
                    company            = r.visitor_request_company,
                    purpose            = r.visitor_request_purpose ?? "",
                    responsible_person = r.visitor_request_responsible_person,
                    requester_name     = r.visitor_request_name,
                    visit_date         = FormatDate(r.visitor_request_visit_date),
                    time_range         = $"{FormatTime(r.visitor_request_time_in)} - {FormatTime(r.visitor_request_time_out)}",
                    num_people         = r.visitor_request_num_people,
                    status             = r.visitor_request_status,
                    approved_by        = r.visitor_request_approved_by,
                    approved_date      = r.visitor_request_approved_datetime.HasValue
                        ? r.visitor_request_approved_datetime.Value.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                        : null,
                    created_date       = r.created_date.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                }).ToList(),
                TotalCount = result.TotalCount,
                TotalPages = result.TotalPages,
                Page       = result.Page,
                PageSize   = result.PageSize
            };
        }

        // spec §6.5: DD-MON-YYYY (uppercase month).
        internal static string FormatDate(DateTime d)
            => d.ToString("dd-MMM-yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();

        internal static string FormatDate(DateOnly d)
            => d.ToString("dd-MMM-yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();

        internal static string FormatTime(TimeSpan t) => t.ToString(@"hh\:mm");
    }
}
