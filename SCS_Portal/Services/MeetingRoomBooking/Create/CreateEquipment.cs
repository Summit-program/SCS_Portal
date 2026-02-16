using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public class CreateEquipmentRequest
    {
        public int meeting_room_id { get; set; }
        public string equipment_name { get; set; } = string.Empty;
        public int? quantity { get; set; }
        public string? remark { get; set; }
        public IFormFile? equipment_image { get; set; }
    }
    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message)> CreateEquipmentAsync(CreateEquipmentRequest request, string employee_id)
        {
            var model = new MasEquipmentModel
            {
                meeting_room_id = request.meeting_room_id,
                equipment_name = request.equipment_name,
                quantity = request.quantity,
                remark = request.remark
            };

            if (request.equipment_image != null && request.equipment_image.Length > 0)
            {
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "EquipmentImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(request.equipment_image.FileName);
                var filePath = Path.Combine(uploadPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await request.equipment_image.CopyToAsync(stream);
                }

                model.equipment_image = $"Images/EquipmentImages/{fileName}";
            }

            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
            model.created_date = DateTimeHelper.NowUnspecified;

            _s1context.MasEquipment.Add(model);
            await _s1context.SaveChangesAsync();

            return (true, "Equipment created successfully");
        }
    }
}
