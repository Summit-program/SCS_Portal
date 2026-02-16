using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Data.Configurations.MeetingRoomBooking
{
    public class MasMeetingRoomConfiguration : IEntityTypeConfiguration<MasMeetingRoomModel>
    {
        public void Configure(EntityTypeBuilder<MasMeetingRoomModel> builder)
        {
            builder.Property(e => e.meeting_room_location)
                .HasConversion<string>();
        }
    }
}
