using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Data.Configurations.MeetingRoomBooking
{
    public class MasEquipmentConfiguration : IEntityTypeConfiguration<MasEquipmentModel>
    {
        public void Configure(EntityTypeBuilder<MasEquipmentModel> builder)
        {
            // No enum conversions needed
        }
    }
}
