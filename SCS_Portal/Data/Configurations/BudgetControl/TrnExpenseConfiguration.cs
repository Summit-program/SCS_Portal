using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class TrnExpenseConfiguration : IEntityTypeConfiguration<TrnExpenseModel>
    {
        public void Configure(EntityTypeBuilder<TrnExpenseModel> builder)
        {
            builder.ToTable("TrnExpense");

            builder.HasOne(e => e.MapGlDept)
                .WithMany()
                .HasForeignKey(e => e.map_gl_dept_id);
        }
    }
}
