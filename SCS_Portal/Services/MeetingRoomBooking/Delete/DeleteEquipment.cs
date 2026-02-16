namespace SCS_Portal.Services.MeetingRoomBooking
{
    public partial class MeetingRoomBookingService
    {
        public async Task<bool> DeleteEquipment(int equipment_id)
        {
            var equipment = await _s1context.MasEquipment.FindAsync(equipment_id);
            if (equipment == null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(equipment.equipment_image))
            {
                var imagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", equipment.equipment_image.TrimStart('/'));
                if (File.Exists(imagePath))
                {
                    File.Delete(imagePath);
                }
            }

            _s1context.MasEquipment.Remove(equipment);
            await _s1context.SaveChangesAsync();

            return true;
        }
    }
}
