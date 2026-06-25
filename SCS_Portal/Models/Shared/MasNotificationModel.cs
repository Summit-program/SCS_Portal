using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    public class MasNotificationModel : BaseModel
    {
        [Key]
        public int notification_id { get; set; }
        public string notification_code { get; set; } = string.Empty;
        public string notification_name { get; set; } = string.Empty;

        // Data-driven binding to the count logic (option B): resolved by reflection at runtime.
        // controller "CarBooking" -> class CarBookingNotiLogic; action "CarApproval" -> method CarApproval(...).
        public string notification_controller { get; set; } = string.Empty;
        public string notification_action { get; set; } = string.Empty;
        // Lower runs first; aggregates that sum other counts use a higher value (e.g. 100).
        public int notification_order { get; set; }

        // Any-of permission gate: newline-separated permission codes. The notification shows if the
        // user holds ANY of them (empty/null = ungated). Free text, no FK — parsed in NotificationService.
        public string? permission_code { get; set; }
        public bool notification_is_active { get; set; } = true;
    }
}
