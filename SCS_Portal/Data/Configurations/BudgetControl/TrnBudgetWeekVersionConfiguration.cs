using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnBudgetWeekVersionConfiguration : IEntityTypeConfiguration<TrnBudgetWeekVersionModel>
    {
        public void Configure(EntityTypeBuilder<TrnBudgetWeekVersionModel> builder)
        {
            builder.ToTable("TrnBudgetWeekVersion");

            builder.HasOne(e => e.Week)
                .WithMany()
                .HasForeignKey(e => e.budget_week_id);
        }
    }
}
