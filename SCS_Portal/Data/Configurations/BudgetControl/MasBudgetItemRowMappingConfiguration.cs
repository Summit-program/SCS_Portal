using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class MasBudgetItemRowMappingConfiguration : IEntityTypeConfiguration<MasBudgetItemRowMappingModel>
    {
        public void Configure(EntityTypeBuilder<MasBudgetItemRowMappingModel> builder)
        {
            builder.ToTable("MasBudgetItemRowMapping");

            builder.HasOne(e => e.BudgetItemRow)
                .WithMany()
                .HasForeignKey(e => e.budget_item_row_id);
        }
    }
}
