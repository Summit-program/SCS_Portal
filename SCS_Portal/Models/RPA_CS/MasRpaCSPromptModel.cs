using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.RPA_CS
{
    public class MasRpaCSPromptModel : BaseModel
    {
        [Key]
        public int rpa_cs_prompt_id { get; set; }
        public string rpa_cs_prompt_customer_shortname { get; set; } = string.Empty;
        public string rpa_cs_prompt_doc_type { get; set; } = string.Empty;
        public string rpa_cs_prompt { get; set; } = string.Empty;
        public bool rpa_cs_prompt_isactive { get; set; }
    }
}
