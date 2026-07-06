using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasNotificationResponsibleConfiguration : IEntityTypeConfiguration<MasNotificationResponsibleModel>
    {
        public void Configure(EntityTypeBuilder<MasNotificationResponsibleModel> builder)
        {
            builder.HasOne(r => r.Notification)
                .WithMany()
                .HasPrincipalKey(n => n.notification_code)
                .HasForeignKey(r => r.notification_code)
                .IsRequired();
        }
    }
}
