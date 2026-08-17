using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnOTMonthConfiguration : IEntityTypeConfiguration<TrnOTMonthModel>
    {
        public void Configure(EntityTypeBuilder<TrnOTMonthModel> builder)
        {
            builder.ToTable("TrnOTMonth");

            // Both ends of month -> weeks are navigations, so the pair is stated once here
            // rather than half here and half on TrnOTWeekConfiguration.
            builder.HasMany(e => e.Weeks)
                .WithOne(w => w.Month)
                .HasForeignKey(w => w.ot_month_id);
        }
    }
}
