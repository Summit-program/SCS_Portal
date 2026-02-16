using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Services.MeetingRoomBooking
{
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

    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message)> CreateRoomAsync(CreateRoomRequest request, string employee_id)
        {
            // Parse location enum
            if (!Enum.TryParse<meeting_room_location_type>(request.meeting_room_location, true, out var locationEnum))
            {
                return (false, $"Invalid location value: '{request.meeting_room_location}'");
            }

            var model = new MasMeetingRoomModel
            {
                meeting_room_name = request.meeting_room_name,
                meeting_room_shortname = request.meeting_room_shortname,
                meeting_room_capacity = request.meeting_room_capacity,
                meeting_room_isactive = request.meeting_room_isactive,
                meeting_room_location = locationEnum
            };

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
                    var property = model.GetType().GetProperty(imageProperties[i]);
                    property?.SetValue(model, relativePath);
                }
            }

            // Set audit fields
            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
            model.created_date = DateTimeHelper.NowUnspecified;
            model.modified_by = null;
            model.modified_date = null;

            _s1context.MasMeetingRoom.Add(model);
            await _s1context.SaveChangesAsync();

            return (true, "Room created successfully");
        }
    }
}
