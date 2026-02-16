using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Data.Configurations.MeetingRoomBooking
{
    public class TrnBookingConfiguration : IEntityTypeConfiguration<TrnBookingModel>
    {
        public void Configure(EntityTypeBuilder<TrnBookingModel> builder)
        {
            builder.Property(e => e.booking_request_status)
                .HasConversion<string>();

            builder.Property(e => e.booking_visitor_group)
                .HasConversion<string>();
        }
    }
}
