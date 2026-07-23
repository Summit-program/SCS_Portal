using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.RPA_AF
{
    public class TrnRpaAFModel : BaseModel
    {
        [Key]
        public int rpa_af_id { get; set; }
        public string? rpa_af_filename { get; set; }
        public string? rpa_af_invoice_no { get; set; }
        public string? rpa_af_po_no { get; set; }
        public string? rpa_af_status { get; set; }
        public string? rpa_af_reason { get; set; }
    }
}
