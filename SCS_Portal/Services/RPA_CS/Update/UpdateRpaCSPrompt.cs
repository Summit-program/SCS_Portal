using SCS_Portal.Constants;

namespace SCS_Portal.Services.RPA_CS
{
    public partial class RpaCSPromptService
    {
        public async Task<(bool success, string message)> UpdateAsync(RpaCSPromptRequest req, string employee_id)
        {
            try
            {
                var entry = await _s1context.MasRpaCSPrompt.FindAsync(req.rpa_cs_prompt_id);
                if (entry == null) return (false, "Record not found.");

                if (string.IsNullOrWhiteSpace(req.rpa_cs_prompt_customer_shortname))
                    return (false, "Customer shortname is required.");
                if (string.IsNullOrWhiteSpace(req.rpa_cs_prompt_doc_type))
                    return (false, "Doc type is required.");
                if (string.IsNullOrWhiteSpace(req.rpa_cs_prompt))
                    return (false, "Prompt is required.");

                entry.rpa_cs_prompt_customer_shortname = req.rpa_cs_prompt_customer_shortname.Trim();
                entry.rpa_cs_prompt_doc_type           = req.rpa_cs_prompt_doc_type.Trim();
                entry.rpa_cs_prompt                    = req.rpa_cs_prompt;
                entry.rpa_cs_prompt_isactive           = req.rpa_cs_prompt_isactive;
                entry.modified_by   = await _employeeLookup.GetEmployeeNameAsync(employee_id);
                entry.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                return (true, "Updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
