using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Data.Configurations.PMCheckSheet
{
    public class TrnCheckSheetDetailConfiguration : IEntityTypeConfiguration<TrnCheckSheetDetailModel>
    {
        public void Configure(EntityTypeBuilder<TrnCheckSheetDetailModel> builder)
        {
            builder.ToTable("TrnCheckSheetDetail");
        }
    }
}
