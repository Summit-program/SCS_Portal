using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Data.Configurations.ScrapRecorder
{
    public class TrnScrapConfiguration : IEntityTypeConfiguration<TrnScrapModel>
    {
        public void Configure(EntityTypeBuilder<TrnScrapModel> builder)
        {
            builder.Property(e => e.scrap_category)
                .HasConversion<string>();

            builder.Property(e => e.scrap_status)
                .HasConversion<string>();
        }
    }
}
