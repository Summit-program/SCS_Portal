using SCS_Portal.Models.CarBooking;

namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface ICarBookingService
    {
        // Car
        Task<(bool success, string message)> CreateCarAsync(CreateCarRequest request, string employee_id);
        Task<(bool success, string message)> UpdateCarAsync(UpdateCarRequest request, string employee_id);
        Task<bool> DeleteCar(int car_id);

        // Car Booking
        Task<(bool success, string message, EmailData? emailData)> CreateCarBookingAsync(TrnCarBookingModel request, string employee_id, string baseUrl);
        Task<(bool success, string message)> UpdateCarBookingAsync(UpdateCarBookingRequest request, string employee_id);
        Task<(bool success, string message)> UpdateCarReturn(UpdateCarReturnRequest request, string employee_id);
        Task<(bool success, string message, EmailData? emailData)> UpdateCarBookingStatusAsync(int car_booking_id, string status, string employee_id);
    }

    public class CreateCarRequest
    {
        public string car_license_plate { get; set; } = string.Empty;
        public string car_category { get; set; } = string.Empty;
        public string car_make { get; set; } = string.Empty;
        public string car_model { get; set; } = string.Empty;
        public int? car_year { get; set; }
        public string? car_vin { get; set; }
        public string? car_color { get; set; }
        public int? car_seat { get; set; }
        public string car_transmission { get; set; } = string.Empty;
        public string car_fuel_type { get; set; } = string.Empty;
        public bool car_isactive { get; set; }
        public DateOnly? car_latest_maintenance { get; set; }
        public DateOnly? car_next_maintenance { get; set; }
        public int? car_next_maintenance_mileage { get; set; }
        public int car_first_mileage { get; set; }
        public IFormFile car_image { get; set; } = null!;
        public IFormFile? car_image2 { get; set; }
        public IFormFile? car_image3 { get; set; }
        public IFormFile? car_image4 { get; set; }
        public IFormFile? car_image5 { get; set; }
    }
    public class UpdateCarRequest
    {
        public int car_id { get; set; }
        public string car_license_plate { get; set; } = string.Empty;
        public string car_category { get; set; } = string.Empty;
        public string car_make { get; set; } = string.Empty;
        public string car_model { get; set; } = string.Empty;
        public int? car_year { get; set; }
        public string? car_vin { get; set; }
        public string? car_color { get; set; }
        public int? car_seat { get; set; }
        public string car_transmission { get; set; } = string.Empty;
        public string car_fuel_type { get; set; } = string.Empty;
        public bool car_isactive { get; set; }
        public DateOnly? car_latest_maintenance { get; set; }
        public DateOnly? car_next_maintenance { get; set; }
        public int? car_next_maintenance_mileage { get; set; }
        public int car_first_mileage { get; set; }
        public IFormFile car_image { get; set; } = null!;
        public IFormFile? car_image2 { get; set; }
        public IFormFile? car_image3 { get; set; }
        public IFormFile? car_image4 { get; set; }
        public IFormFile? car_image5 { get; set; }
    }
    public class UpdateCarBookingRequest
    {
        public int car_booking_id { get; set; }
        public string car_booking_title { get; set; } = string.Empty;
        public DateTime car_booking_from { get; set; }
        public DateTime car_booking_to { get; set; }
        public string? car_booking_reason { get; set; }
    }
    public class UpdateCarReturnRequest
    {
        public int car_booking_id { get; set; }
        public int car_mileage_after { get; set; }
        public DateTime car_returned_date { get; set; }
    }
}
