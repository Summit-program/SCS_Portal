using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class MasBudgetItemEditDeptConfiguration : IEntityTypeConfiguration<MasBudgetItemEditDeptModel>
    {
        public void Configure(EntityTypeBuilder<MasBudgetItemEditDeptModel> builder)
        {
            builder.ToTable("MasBudgetItemEditDept");
        }
    }
}
