using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.CarBooking
{
    public class MasCarModel : BaseModel
    {
        [Key]
        public int car_id { get; set; }
        public string car_license_plate { get; set; } = string.Empty;
        public car_category_type car_category { get; set; }
        public string car_make { get; set; } = string.Empty;
        public string car_model { get; set; } = string.Empty;
        public int? car_year { get; set; }
        public string? car_vin { get; set; }
        public string? car_color { get; set; }
        public int? car_seat { get; set; }
        public car_transmission_type car_transmission { get; set; }
        public car_fuel_type car_fuel_type { get; set; }
        public bool car_isactive { get; set; }
        public string car_image { get; set; } = string.Empty;
        public string? car_image2 { get; set; }
        public string? car_image3 { get; set; }
        public string? car_image4 { get; set; }
        public string? car_image5 { get; set; }
        public DateOnly? car_latest_maintenance { get; set; }
        public DateOnly? car_next_maintenance { get; set; }
        public int? car_next_maintenance_mileage { get; set; }
        public int car_first_mileage { get; set; }
    }
}
