using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Data.Configurations.DummyTracking
{
    public class MasDummyCameraExcludeConfiguration : IEntityTypeConfiguration<MasDummyCameraExcludeModel>
    {
        public void Configure(EntityTypeBuilder<MasDummyCameraExcludeModel> builder)
        {
            builder.ToTable("MasDummyCameraExclude");
            builder.HasKey(e => e.dummy_camera_exclude_id);
        }
    }
}
