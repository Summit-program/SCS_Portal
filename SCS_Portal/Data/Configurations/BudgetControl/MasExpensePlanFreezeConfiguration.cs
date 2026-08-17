using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class MasExpensePlanFreezeConfiguration : IEntityTypeConfiguration<MasExpensePlanFreezeModel>
    {
        public void Configure(EntityTypeBuilder<MasExpensePlanFreezeModel> builder)
        {
            builder.ToTable("MasExpensePlanFreeze");

            // The key is the budget year itself, not a surrogate — the column is not an
            // IDENTITY in the database and SetExpensePlanFreezeAsync assigns it. Said
            // explicitly because EF Core's default for an integer key is ValueGeneratedOnAdd.
            builder.Property(e => e.Year).ValueGeneratedNever();
        }
    }
}
