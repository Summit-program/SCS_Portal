using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.MeetingRoomBooking
{
    [Table("TrnBooking")]

    public class TrnBookingModel : BaseModel
    {
        [Key]
        public int booking_id { get; set; }
        public string booking_title { get; set; } = string.Empty;
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string? booking_reason { get; set; }
        public booking_request_status_type booking_request_status { get; set; }
        public int? booking_approved_by { get; set; }
        public DateTime? booking_approved_on { get; set; }
        public booking_visitor_group_type booking_visitor_group { get; set; }
        public int booking_participant_number { get; set; }
        public int emp_id { get; set; }
        public int meeting_room_id { get; set; }
    }
}
