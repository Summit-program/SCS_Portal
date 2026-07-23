using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Data.Configurations.PMCheckSheet
{
    public class TrnCheckSheetConfiguration : IEntityTypeConfiguration<TrnCheckSheetModel>
    {
        public void Configure(EntityTypeBuilder<TrnCheckSheetModel> builder)
        {
            builder.ToTable("TrnCheckSheet");
            builder.Property(e => e.check_sheet_status).HasDefaultValue("pending");
        }
    }
}
