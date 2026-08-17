using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class MasBudgetCategoryConfiguration : IEntityTypeConfiguration<MasBudgetCategoryModel>
    {
        public void Configure(EntityTypeBuilder<MasBudgetCategoryModel> builder)
        {
            builder.ToTable("MasBudgetCategory");
        }
    }
}
