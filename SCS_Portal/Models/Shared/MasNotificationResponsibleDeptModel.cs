using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    // Assigns a notification to a whole department. At send time this expands to every
    // active employee in the department (those with an email), merged with the per-person
    // responsibles. notification_code is a plain code column (no DB FK); cmb2code is the dept key.
    public class MasNotificationResponsibleDeptModel : BaseModel
    {
        [Key]
        public int notification_responsible_dept_id { get; set; }
        public string notification_code { get; set; } = string.Empty;
        public string cmb2code { get; set; } = string.Empty;   // Tiger PNM_Cmb2.Cmb2Code, e.g. "06IT" — the dept key
        public bool notification_responsible_is_active { get; set; } = true;
    }
}
