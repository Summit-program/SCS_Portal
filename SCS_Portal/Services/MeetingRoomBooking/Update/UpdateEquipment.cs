using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public class UpdateEquipmentRequest
    {
        public int equipment_id { get; set; }
        public int meeting_room_id { get; set; }
        public string equipment_name { get; set; } = string.Empty;
        public int? quantity { get; set; }
        public string? remark { get; set; }
        public IFormFile? equipment_image { get; set; }
    }
    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message)> UpdateEquipmentAsync(UpdateEquipmentRequest request, string employee_id)
        {
            var equipment = await _s1context.MasEquipment.FindAsync(request.equipment_id);
            if (equipment == null)
            {
                return (false, "Equipment not found");
            }

            // Update fields
            equipment.meeting_room_id = request.meeting_room_id;
            equipment.equipment_name = request.equipment_name;
            equipment.quantity = request.quantity;
            equipment.remark = request.remark;

            // Handle image upload if new image provided
            if (request.equipment_image != null && request.equipment_image.Length > 0)
            {
                // Delete old image if exists
                if (!string.IsNullOrEmpty(equipment.equipment_image))
                {
                    var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", equipment.equipment_image.TrimStart('/'));
                    if (File.Exists(oldImagePath))
                    {
                        File.Delete(oldImagePath);
                    }
                }

                // Create directory if it doesn't exist
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "EquipmentImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                // Generate unique filename
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(request.equipment_image.FileName);
                var filePath = Path.Combine(uploadPath, fileName);

                // Save file
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await request.equipment_image.CopyToAsync(stream);
                }

                // Store relative path in model
                equipment.equipment_image = $"Images/EquipmentImages/{fileName}";
            }

            // Set audit fields
            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            equipment.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            equipment.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();

            return (true, "Equipment updated successfully");
        }

    }
}
