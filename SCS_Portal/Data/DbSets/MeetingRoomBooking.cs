using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasMeetingRoomModel> MasMeetingRoom { get; set; }
        public DbSet<MasEquipmentModel> MasEquipment { get; set; }
        public DbSet<TrnBookingModel> TrnBooking { get; set; }
    }
}
