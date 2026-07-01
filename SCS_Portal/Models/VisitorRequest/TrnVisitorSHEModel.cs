using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.VisitorRequest
{
    // One SHE record per visitor request (flat snapshot of the SHE checklist answers).
    public class TrnVisitorSHEModel : BaseModel
    {
        [Key]
        public int visitor_she_id { get; set; }
        public int visitor_request_id { get; set; }

        public bool? visitor_she_is_related { get; set; }        // เกี่ยวข้อง = true / ไม่เกี่ยวข้อง = false
        public bool? visitor_she_is_used_to_work { get; set; }   // เคย = true / ไม่เคย = false
        public string? visitor_she_work_type { get; set; }       // general / hot_work / work_at_height / crane / electrical / other
        public string? visitor_she_work_type_other { get; set; } // free text when work_type = other

        public bool visitor_she_chk_equipment_brought { get; set; }
        public bool visitor_she_chk_cert_height { get; set; }
        public bool visitor_she_chk_health_check { get; set; }
        public bool visitor_she_chk_cert_crane { get; set; }
    }
}
