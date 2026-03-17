using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Data.Configurations.RPA_CS
{
    public class TrnSaleOrderLineConfiguration : IEntityTypeConfiguration<TrnSaleOrderLineModel>
    {
        public void Configure(EntityTypeBuilder<TrnSaleOrderLineModel> builder)
        {
            builder.ToTable("TrnSaleOrderLine");
        }
    }
}
