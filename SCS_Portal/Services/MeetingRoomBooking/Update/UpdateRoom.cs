using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.MeetingRoomBooking
{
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

    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message)> UpdateRoomAsync(UpdateRoomRequest request, string employee_id)
        {
            var room = await _s1context.MasMeetingRoom.FindAsync(request.meeting_room_id);
            if (room == null)
            {
                return (false, "Room not found");
            }

            // Update basic fields
            room.meeting_room_name = request.meeting_room_name;
            room.meeting_room_shortname = request.meeting_room_shortname;
            room.meeting_room_capacity = request.meeting_room_capacity;
            room.meeting_room_isactive = request.meeting_room_isactive;

            // Parse location enum
            if (!Enum.TryParse<meeting_room_location_type>(request.meeting_room_location, true, out var locationEnum))
            {
                return (false, $"Invalid location value: '{request.meeting_room_location}'");
            }
            room.meeting_room_location = locationEnum;

            // Create directory if it doesn't exist
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "MeetingRoomImages");
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            // Handle all 5 image uploads
            var images = new[] { request.meeting_room_image, request.meeting_room_image2, request.meeting_room_image3,
                        request.meeting_room_image4, request.meeting_room_image5 };
            var imageProperties = new[] { "meeting_room_image", "meeting_room_image2", "meeting_room_image3",
                                  "meeting_room_image4", "meeting_room_image5" };

            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img != null && img.Length > 0)
                {
                    var property = room.GetType().GetProperty(imageProperties[i]);
                    var currentImagePath = property?.GetValue(room) as string;

                    // Delete old image if exists
                    if (!string.IsNullOrEmpty(currentImagePath))
                    {
                        var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", currentImagePath.TrimStart('/'));
                        if (File.Exists(oldImagePath))
                        {
                            File.Delete(oldImagePath);
                        }
                    }

                    // Generate unique filename
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(img.FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    // Save file
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await img.CopyToAsync(stream);
                    }

                    // Store relative path in model
                    var relativePath = $"Images/MeetingRoomImages/{fileName}";
                    property?.SetValue(room, relativePath);
                }
            }

            // Set audit fields
            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            room.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            room.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();

            return (true, "Room updated successfully");
        }
    }
}
