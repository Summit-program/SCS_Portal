using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasNotificationConfiguration : IEntityTypeConfiguration<MasNotificationModel>
    {
        public void Configure(EntityTypeBuilder<MasNotificationModel> builder)
        {
            // permission_code is a free-text newline-separated any-of list (no FK to MasPermission).
            builder.Property(n => n.permission_code).HasMaxLength(50);
        }
    }
}
