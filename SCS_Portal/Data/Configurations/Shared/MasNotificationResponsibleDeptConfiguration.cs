using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasNotificationResponsibleDeptConfiguration : IEntityTypeConfiguration<MasNotificationResponsibleDeptModel>
    {
        public void Configure(EntityTypeBuilder<MasNotificationResponsibleDeptModel> builder)
        {
            builder.ToTable("MasNotificationResponsibleDept");
            builder.HasKey(r => r.notification_responsible_dept_id);
            // notification_code is a plain code column — no navigation/FK (matches the DB).
        }
    }
}
