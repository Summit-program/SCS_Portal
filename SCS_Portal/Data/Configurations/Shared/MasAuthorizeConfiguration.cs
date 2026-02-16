using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.CarBooking;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasAuthorizeConfiguration : IEntityTypeConfiguration<MasAuthorizeModel>
    {
        public void Configure(EntityTypeBuilder<MasAuthorizeModel> builder)
        {
            // No enum conversions needed
        }
    }
}
