using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.CarBooking;

namespace SCS_Portal.Data.Configurations.CarBooking
{
    public class TrnCarBookingConfiguration : IEntityTypeConfiguration<TrnCarBookingModel>
    {
        public void Configure(EntityTypeBuilder<TrnCarBookingModel> builder)
        {
            builder.Property(e => e.car_booking_request_status)
                .HasConversion<string>();
        }
    }
}
