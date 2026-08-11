using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Data.Configurations.PMCheckSheet
{
    public class MasCheckItemConfiguration : IEntityTypeConfiguration<MasCheckItemModel>
    {
        public void Configure(EntityTypeBuilder<MasCheckItemModel> builder)
        {
            builder.ToTable("MasCheckItem");
            builder.Property(e => e.check_item_dept)
                .HasConversion<string>();
        }
    }
}
