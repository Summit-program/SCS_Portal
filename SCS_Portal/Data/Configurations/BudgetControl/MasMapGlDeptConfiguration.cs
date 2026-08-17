using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data.Configurations.BudgetControl
{
    public class MasMapGlDeptConfiguration : IEntityTypeConfiguration<MasMapGlDeptModel>
    {
        public void Configure(EntityTypeBuilder<MasMapGlDeptModel> builder)
        {
            builder.ToTable("MasMapGlDept");
        }
    }
}
