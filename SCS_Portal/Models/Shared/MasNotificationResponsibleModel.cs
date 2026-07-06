using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    public class MasNotificationResponsibleModel : BaseModel
    {
        [Key]
        public int notification_responsible_id { get; set; }
        public string notification_code { get; set; } = string.Empty;
        public decimal personID { get; set; }
        public bool notification_responsible_is_active { get; set; } = true;

        public MasNotificationModel? Notification { get; set; }
    }
}
