using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class MasBudgetItemRowConfiguration : IEntityTypeConfiguration<MasBudgetItemRowModel>
    {
        public void Configure(EntityTypeBuilder<MasBudgetItemRowModel> builder)
        {
            builder.ToTable("MasBudgetItemRow");

            builder.HasOne(e => e.BudgetItem)
                .WithMany()
                .HasForeignKey(e => e.budget_item_id);
        }
    }
}
