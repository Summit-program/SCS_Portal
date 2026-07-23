using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasNotificationModel> MasNotification { get; set; }
        public DbSet<MasNotificationResponsibleModel> MasNotificationResponsible { get; set; }
        public DbSet<MasNotificationResponsibleDeptModel> MasNotificationResponsibleDept { get; set; }
    }
}
