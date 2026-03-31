using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public partial class MeetingRoomBookingService
    {
        public async Task<bool> DeleteRoomAsync(int meeting_room_id)
        {
            var room = await _s1context.MasMeetingRoom.FindAsync(meeting_room_id);
            if (room == null)
            {
                return false;
            }

            // Delete all associated images
            DeleteRoomImages(room);

            _s1context.MasMeetingRoom.Remove(room);
            await _s1context.SaveChangesAsync();

            return true;
        }
        private void DeleteRoomImages(MasMeetingRoomModel room)
        {
            var imageProperties = new[] {
                "meeting_room_image", "meeting_room_image2", "meeting_room_image3",
                "meeting_room_image4", "meeting_room_image5"
            };

            foreach (var propertyName in imageProperties)
            {
                var property = room.GetType().GetProperty(propertyName);
                var imagePath = property?.GetValue(room) as string;

                if (!string.IsNullOrEmpty(imagePath))
                {
                    var fullPath = Path.Combine(@"D:\S1_Images", imagePath.TrimStart('/').Substring("Images/".Length));
                    if (File.Exists(fullPath))
                    {
                        File.Delete(fullPath);
                    }
                }
            }
        }
    }
}
