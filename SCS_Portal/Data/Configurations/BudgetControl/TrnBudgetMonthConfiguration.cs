using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnBudgetMonthConfiguration : IEntityTypeConfiguration<TrnBudgetMonthModel>
    {
        public void Configure(EntityTypeBuilder<TrnBudgetMonthModel> builder)
        {
            builder.ToTable("TrnBudgetMonth");

            // Both ends of month -> weeks are navigations, so the pair is stated once here
            // rather than half here and half on TrnBudgetWeekConfiguration.
            builder.HasMany(e => e.Weeks)
                .WithOne(w => w.Month)
                .HasForeignKey(w => w.budget_month_id);
        }
    }
}
