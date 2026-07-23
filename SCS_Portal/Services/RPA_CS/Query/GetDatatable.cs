using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.RPA_CS
{
    public class RpaCSPromptDatatableParams
    {
        public int page { get; set; } = 1;
        public int pageSize { get; set; } = 10;
        public string? sortCol { get; set; }
        public string? sortDir { get; set; }
        public string? customerShortname { get; set; }
        public string? docType { get; set; }
        public bool? isActive { get; set; }
    }

    public class RpaCSPromptRow
    {
        public int rpa_cs_prompt_id { get; set; }
        public string rpa_cs_prompt_customer_shortname { get; set; } = "";
        public string rpa_cs_prompt_doc_type { get; set; } = "";
        public string rpa_cs_prompt { get; set; } = "";
        public bool rpa_cs_prompt_isactive { get; set; }
        public string? created_by { get; set; }
        public string created_date { get; set; } = "";
        public string? modified_by { get; set; }
        public string? modified_date { get; set; }
    }

    public class RpaCSPromptDatatableResponse
    {
        public bool success { get; set; } = true;
        public List<RpaCSPromptRow> data { get; set; } = new();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public partial class RpaCSPromptService
    {
        public RpaCSPromptDatatableResponse GetDatatable(RpaCSPromptDatatableParams p)
        {
            var query = _s1context.MasRpaCSPrompt.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(p.customerShortname))
                query = query.Where(r => r.rpa_cs_prompt_customer_shortname.Contains(p.customerShortname));
            if (!string.IsNullOrWhiteSpace(p.docType))
                query = query.Where(r => r.rpa_cs_prompt_doc_type.Contains(p.docType));
            if (p.isActive.HasValue)
                query = query.Where(r => r.rpa_cs_prompt_isactive == p.isActive.Value);

            var result = _dataTableService.Query(query, p.page, p.pageSize, p.sortCol ?? "rpa_cs_prompt_id", p.sortDir ?? "desc");

            return new RpaCSPromptDatatableResponse
            {
                data = result.Data.Select(r => new RpaCSPromptRow
                {
                    rpa_cs_prompt_id                 = r.rpa_cs_prompt_id,
                    rpa_cs_prompt_customer_shortname = r.rpa_cs_prompt_customer_shortname,
                    rpa_cs_prompt_doc_type           = r.rpa_cs_prompt_doc_type,
                    rpa_cs_prompt                    = r.rpa_cs_prompt,
                    rpa_cs_prompt_isactive           = r.rpa_cs_prompt_isactive,
                    created_by                       = r.created_by,
                    created_date                     = r.created_date.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    modified_by                      = r.modified_by,
                    modified_date                    = r.modified_date?.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                }).ToList(),
                TotalCount = result.TotalCount,
                TotalPages = result.TotalPages,
                Page       = result.Page,
                PageSize   = result.PageSize
            };
        }
    }
}
