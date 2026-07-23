using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Data.Configurations.Permission
{
    public class MasPersonPermissionConfiguration : IEntityTypeConfiguration<MasPersonPermissionModel>
    {
        public void Configure(EntityTypeBuilder<MasPersonPermissionModel> builder)
        {
            builder.HasKey(pp => new { pp.personID, pp.permission_code });
        }
    }
}
