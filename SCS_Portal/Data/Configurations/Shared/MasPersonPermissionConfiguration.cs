using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasPersonPermissionConfiguration : IEntityTypeConfiguration<MasPersonPermissionModel>
    {
        public void Configure(EntityTypeBuilder<MasPersonPermissionModel> builder)
        {
            builder.HasKey(pp => new { pp.personID, pp.permission_code });
        }
    }
}
