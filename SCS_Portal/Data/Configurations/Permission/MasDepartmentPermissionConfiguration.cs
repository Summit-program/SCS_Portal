using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Data.Configurations.Permission
{
    public class MasDepartmentPermissionConfiguration : IEntityTypeConfiguration<MasDepartmentPermissionModel>
    {
        public void Configure(EntityTypeBuilder<MasDepartmentPermissionModel> builder)
        {
            builder.ToTable("MasDepartmentPermission");
            builder.HasKey(dp => dp.dept_perm_id);
        }
    }
}
