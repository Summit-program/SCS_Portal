using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Data.Configurations.ScrapRecorder
{
    public class MasMapWorkCenterConfiguration : IEntityTypeConfiguration<MasMapWorkCenterModel>
    {
        public void Configure(EntityTypeBuilder<MasMapWorkCenterModel> builder)
        {
            builder.Property(e => e.map_work_center_dept)
                .HasConversion<string>();
        }
    }
}
