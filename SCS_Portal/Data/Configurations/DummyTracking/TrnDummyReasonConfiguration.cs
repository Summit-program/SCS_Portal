using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Data.Configurations.DummyTracking
{
    public class TrnDummyReasonConfiguration : IEntityTypeConfiguration<TrnDummyReasonModel>
    {
        public void Configure(EntityTypeBuilder<TrnDummyReasonModel> builder)
        {
            builder.ToTable("TrnDummyReason");
            builder.HasKey(e => e.dummy_reason_id);

            builder.HasIndex(e => new { e.dummy_tracking_id, e.reason_cam_id }).IsUnique();
        }
    }
}
