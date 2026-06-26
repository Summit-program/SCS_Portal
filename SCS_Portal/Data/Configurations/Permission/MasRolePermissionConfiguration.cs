using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Data.Configurations.Permission
{
    public class MasRolePermissionConfiguration : IEntityTypeConfiguration<MasRolePermissionModel>
    {
        public void Configure(EntityTypeBuilder<MasRolePermissionModel> builder)
        {
            builder.HasKey(rp => new { rp.role_id, rp.permission_code });

            builder.HasOne(rp => rp.Role)
                .WithMany(r => r.RolePermissions)
                .HasForeignKey(rp => rp.role_id);

            builder.HasOne(rp => rp.Permission)
                .WithMany(p => p.RolePermissions)
                .HasForeignKey(rp => rp.permission_code);
        }
    }
}
