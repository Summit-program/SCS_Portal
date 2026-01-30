using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.CarBooking
{
    public class TrnCarBookingModel : BaseModel
    {
        [Key]
        public int car_booking_id { get; set; }
        public int emp_id { get; set; }
        public int car_id { get; set; }
        public string car_booking_title { get; set; } = string.Empty;
        public string? car_booking_reason { get; set; }
        public DateTime car_booking_from { get; set; }
        public DateTime car_booking_to { get; set; }
        public booking_request_status_type car_booking_request_status { get; set; }
        public int? car_booking_approved_by { get; set; }
        public DateTime? car_booking_approved_on { get; set; }
        public int car_mileage_before { get; set; }
        public int car_mileage_after { get; set; }
        public DateTime? car_returned_date { get; set; }
    }
}
