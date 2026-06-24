using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Data.Configurations.DummyTracking
{
    public class TrnDummyTrackingConfiguration : IEntityTypeConfiguration<TrnDummyTrackingModel>
    {
        public void Configure(EntityTypeBuilder<TrnDummyTrackingModel> builder)
        {
            builder.ToTable("TrnDummyTracking");
            builder.HasKey(e => e.dummy_tracking_id);
            builder.Property(e => e.dummy_tracking_status).HasDefaultValue("pending");
        }
    }
}
