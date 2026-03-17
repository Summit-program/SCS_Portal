using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Data.Configurations.RPA_CS
{
    public class TrnSaleOrderConfiguration : IEntityTypeConfiguration<TrnSaleOrderModel>
    {
        public void Configure(EntityTypeBuilder<TrnSaleOrderModel> builder)
        {
            builder.ToTable("TrnSaleOrder");
            builder.HasMany(o => o.SaleOrderLines)
                .WithOne(l => l.SaleOrder)
                .HasForeignKey(l => l.sale_order_id)
                .HasConstraintName("FK_TrnSaleOrderLine_TrnSaleOrder")
                .IsRequired(false);
        }
    }
}
