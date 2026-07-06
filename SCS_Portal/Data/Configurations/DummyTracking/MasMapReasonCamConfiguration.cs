using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Data.Configurations.DummyTracking
{
    public class MasMapReasonCamConfiguration : IEntityTypeConfiguration<MasMapReasonCamModel>
    {
        public void Configure(EntityTypeBuilder<MasMapReasonCamModel> builder)
        {
            builder.ToTable("MasMapReasonCam");
            builder.HasKey(e => e.reason_cam_id);
        }
    }
}
