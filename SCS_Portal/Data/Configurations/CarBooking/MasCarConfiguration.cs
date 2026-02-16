using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.CarBooking;

namespace SCS_Portal.Data.Configurations.CarBooking
{
    public class MasCarConfiguration : IEntityTypeConfiguration<MasCarModel>
    {
        public void Configure(EntityTypeBuilder<MasCarModel> builder)
        {
            builder.Property(e => e.car_transmission)
                .HasConversion<string>();

            builder.Property(e => e.car_fuel_type)
                .HasConversion<string>();

            builder.Property(e => e.car_category)
                .HasConversion<string>();
        }
    }
}
