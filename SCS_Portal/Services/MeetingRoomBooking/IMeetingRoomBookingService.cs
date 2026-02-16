namespace SCS_Portal.Services.MeetingRoomBooking
{
    public interface IMeetingRoomBookingService
    {
        // Meeting Room
        Task<(bool success, string message)> CreateRoomAsync(CreateRoomRequest request, string employee_id);
        Task<(bool success, string message)> UpdateRoomAsync(UpdateRoomRequest request, string employee_id);
        Task<bool> DeleteRoomAsync(int meeting_room_id);

        // Booking
        Task<(bool success, string message, EmailData? emailData)> CreateBookingAsync(CreateBookingRequest request, string employee_id, string baseUrl);
        Task<(bool success, string message)> UpdateBookingAsync(UpdateBookingRequest request, string employee_id);
        Task<(bool success, string message)> UpdateBookingStatusAsync(int booking_id, string status, string employee_id);

        // Equipment
        Task<(bool success, string message)> CreateEquipmentAsync(CreateEquipmentRequest request, string employee_id);
        Task<(bool success, string message)> UpdateEquipmentAsync(UpdateEquipmentRequest request, string employee_id);
        Task<bool> DeleteEquipment(int equipment_id);
    }

    // Shared DTOs (used by multiple methods)
    public class EmailData
    {
        public string title { get; set; } = string.Empty;
        public string ToEmail { get; set; } = string.Empty;
        public string CcEmails { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }

}
