using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Data.Configurations.DummyTracking
{
    public class MasDummyCameraConfiguration : IEntityTypeConfiguration<MasDummyCameraModel>
    {
        public void Configure(EntityTypeBuilder<MasDummyCameraModel> builder)
        {
            builder.ToTable("MasDummyCamera");
            builder.HasKey(e => e.dummy_camera_id);
        }
    }
}
