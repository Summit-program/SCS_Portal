using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnExpenseVersionConfiguration : IEntityTypeConfiguration<TrnExpenseVersionModel>
    {
        public void Configure(EntityTypeBuilder<TrnExpenseVersionModel> builder)
        {
            builder.ToTable("TrnExpenseVersion");

            builder.HasOne(e => e.Expense)
                .WithMany()
                .HasForeignKey(e => e.expense_id);
        }
    }
}
