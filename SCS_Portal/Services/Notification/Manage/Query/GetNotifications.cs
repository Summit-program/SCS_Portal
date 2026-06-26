using SCS_Portal.Models.Permission;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public List<MasNotificationModel> GetAllNotifications() =>
            _s1context.MasNotification
                .OrderBy(n => n.notification_code)
                .ToList();

        public List<MasPermissionModel> GetPermissionOptions() =>
            _s1context.MasPermission
                .Where(p => p.permission_isactive)
                .OrderBy(p => p.permission_code)
                .ToList();
    }
}
