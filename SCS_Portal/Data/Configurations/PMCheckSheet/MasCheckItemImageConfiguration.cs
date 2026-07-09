using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Data.Configurations.PMCheckSheet
{
    public class MasCheckItemImageConfiguration : IEntityTypeConfiguration<MasCheckItemImageModel>
    {
        public void Configure(EntityTypeBuilder<MasCheckItemImageModel> builder)
        {
            builder.ToTable("MasCheckItemImage");
        }
    }
}
