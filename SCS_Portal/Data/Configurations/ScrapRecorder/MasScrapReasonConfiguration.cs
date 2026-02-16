using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Data.Configurations.ScrapRecorder
{
    public class MasScrapReasonConfiguration : IEntityTypeConfiguration<MasScrapReasonModel>
    {
        public void Configure(EntityTypeBuilder<MasScrapReasonModel> builder)
        {
            builder.Property(e => e.scrap_reason_dept)
                .HasConversion<string>();

            builder.Property(e => e.scrap_reason_category)
                .HasConversion<string>();
        }
    }
}
