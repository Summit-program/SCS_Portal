using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnBudgetMonthVersionConfiguration : IEntityTypeConfiguration<TrnBudgetMonthVersionModel>
    {
        public void Configure(EntityTypeBuilder<TrnBudgetMonthVersionModel> builder)
        {
            builder.ToTable("TrnBudgetMonthVersion");

            builder.HasOne(e => e.Month)
                .WithMany()
                .HasForeignKey(e => e.budget_month_id);
        }
    }
}
