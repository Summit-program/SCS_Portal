using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnBudgetWeekConfiguration : IEntityTypeConfiguration<TrnBudgetWeekModel>
    {
        public void Configure(EntityTypeBuilder<TrnBudgetWeekModel> builder)
        {
            builder.ToTable("TrnBudgetWeek");

            // The relationship to TrnBudgetMonth is declared on TrnBudgetMonthConfiguration
            // (HasMany(Weeks).WithOne(Month)) — stating it twice would be the same edge twice.
        }
    }
}
