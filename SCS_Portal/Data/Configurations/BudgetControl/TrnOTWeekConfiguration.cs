using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnOTWeekConfiguration : IEntityTypeConfiguration<TrnOTWeekModel>
    {
        public void Configure(EntityTypeBuilder<TrnOTWeekModel> builder)
        {
            builder.ToTable("TrnOTWeek");

            // The relationship to TrnOTMonth is declared on TrnOTMonthConfiguration
            // (HasMany(Weeks).WithOne(Month)) — stating it twice would be the same edge twice.
        }
    }
}
