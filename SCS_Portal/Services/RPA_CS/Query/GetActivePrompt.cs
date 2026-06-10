using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Services.RPA_CS
{
    public partial class RpaCSPromptService
    {
        private const string DefaultCustomerShortname = "DEFAULT";

        // Used by the RPA/n8n consumer: returns the most recently created active prompt
        // matching the given customer shortname + doc type. If no prompt exists for that
        // customer, falls back to the "DEFAULT" customer with the same doc type.
        public MasRpaCSPromptModel? GetActivePrompt(string customerShortname, string docType)
        {
            return FindActivePrompt(customerShortname, docType)
                ?? FindActivePrompt(DefaultCustomerShortname, docType);
        }

        private MasRpaCSPromptModel? FindActivePrompt(string customerShortname, string docType)
        {
            return _s1context.MasRpaCSPrompt.AsNoTracking()
                .Where(r => r.rpa_cs_prompt_isactive
                         && r.rpa_cs_prompt_customer_shortname == customerShortname
                         && r.rpa_cs_prompt_doc_type == docType)
                .OrderByDescending(r => r.rpa_cs_prompt_id)
                .FirstOrDefault();
        }
    }
}
