using SCS_Portal.Models.CarBooking;

namespace SCS_Portal.Services.CarBooking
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
    public class EmailData
    {
        public string title { get; set; } = string.Empty;
        public string ToEmail { get; set; } = string.Empty;
        public string CcEmails { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }
}
