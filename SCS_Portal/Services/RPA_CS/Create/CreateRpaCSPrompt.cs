using SCS_Portal.Constants;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Services.RPA_CS
{
    public class RpaCSPromptRequest
    {
        public int rpa_cs_prompt_id { get; set; }
        public string? rpa_cs_prompt_customer_shortname { get; set; }
        public string? rpa_cs_prompt_doc_type { get; set; }
        public string? rpa_cs_prompt { get; set; }
        public bool rpa_cs_prompt_isactive { get; set; }
    }

    public partial class RpaCSPromptService
    {
        public async Task<(bool success, string message)> CreateAsync(RpaCSPromptRequest req, string employee_id)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(req.rpa_cs_prompt_customer_shortname))
                    return (false, "Customer shortname is required.");
                if (string.IsNullOrWhiteSpace(req.rpa_cs_prompt_doc_type))
                    return (false, "Doc type is required.");
                if (string.IsNullOrWhiteSpace(req.rpa_cs_prompt))
                    return (false, "Prompt is required.");

                _s1context.MasRpaCSPrompt.Add(new MasRpaCSPromptModel
                {
                    rpa_cs_prompt_customer_shortname = req.rpa_cs_prompt_customer_shortname.Trim(),
                    rpa_cs_prompt_doc_type           = req.rpa_cs_prompt_doc_type.Trim(),
                    rpa_cs_prompt                    = req.rpa_cs_prompt,
                    rpa_cs_prompt_isactive           = req.rpa_cs_prompt_isactive,
                    created_by   = await _employeeLookup.GetEmployeeNameAsync(employee_id),
                    created_date = DateTimeHelper.NowUnspecified
                });
                await _s1context.SaveChangesAsync();
                return (true, "Created successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
