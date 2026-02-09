
namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface IMeetingRoomBookingService
    {
        // Meeting Room
        Task<(bool success, string message)> CreateRoomAsync(CreateRoomRequest request, string employee_id);
        Task<(bool success, string message)> UpdateRoomAsync(UpdateRoomRequest request, string employee_id);
        // Booking
        Task<(bool success, string message, EmailData? emailData)> CreateBookingAsync(CreateBookingRequest request, string employee_id, string baseUrl);
        Task<(bool success, string message)> UpdateBookingAsync(UpdateBookingRequest request, string employee_id);
        Task<(bool success, string message)> UpdateBookingStatusAsync(int booking_id, string status, string employee_id);
        Task<bool> DeleteRoomAsync(int meeting_room_id);

        // Equipment
        Task<(bool success, string message)> CreateEquipmentAsync(CreateEquipmentRequest request, string employee_id);
        Task<(bool success, string message)> UpdateEquipmentAsync(UpdateEquipmentRequest request, string employee_id);
        Task<bool> DeleteEquipment(int equipment_id);
    }

    // Meeting Room
    public class CreateRoomRequest
    {
        public string meeting_room_name { get; set; } = string.Empty;
        public string? meeting_room_shortname { get; set; }
        public string meeting_room_location { get; set; } = string.Empty;
        public int meeting_room_capacity { get; set; }
        public bool meeting_room_isactive { get; set; }
        public IFormFile? meeting_room_image { get; set; }
        public IFormFile? meeting_room_image2 { get; set; }
        public IFormFile? meeting_room_image3 { get; set; }
        public IFormFile? meeting_room_image4 { get; set; }
        public IFormFile? meeting_room_image5 { get; set; }
    }
    public class UpdateRoomRequest
    {
        public int meeting_room_id { get; set; }
        public string meeting_room_name { get; set; } = string.Empty;
        public string? meeting_room_shortname { get; set; }
        public string meeting_room_location { get; set; } = string.Empty;
        public int meeting_room_capacity { get; set; }
        public bool meeting_room_isactive { get; set; }
        public IFormFile? meeting_room_image { get; set; }
        public IFormFile? meeting_room_image2 { get; set; }
        public IFormFile? meeting_room_image3 { get; set; }
        public IFormFile? meeting_room_image4 { get; set; }
        public IFormFile? meeting_room_image5 { get; set; }
    }

    // Booking
    public class CreateBookingRequest
    {
        public string booking_title { get; set; } = string.Empty;
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string? booking_reason { get; set; }
        public string booking_visitor_group { get; set; } = string.Empty;
        public int booking_participant_number { get; set; }
        public int meeting_room_id { get; set; }
    }

    public class UpdateBookingRequest
    {
        public int booking_id { get; set; }
        public string booking_title { get; set; } = string.Empty;
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string? booking_reason { get; set; }
        public string booking_visitor_group { get; set; } = string.Empty;
        public int booking_participant_number { get; set; }
    }

    // Equipment
    public class CreateEquipmentRequest
    {
        public int meeting_room_id { get; set; }
        public string equipment_name { get; set; } = string.Empty;
        public int? quantity { get; set; }
        public string? remark { get; set; }
        public IFormFile? equipment_image { get; set; }
    }
    public class UpdateEquipmentRequest
    {
        public int equipment_id { get; set; }
        public int meeting_room_id { get; set; }
        public string equipment_name { get; set; } = string.Empty;
        public int? quantity { get; set; }
        public string? remark { get; set; }
        public IFormFile? equipment_image { get; set; }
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