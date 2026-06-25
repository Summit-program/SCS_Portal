using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public async Task<(bool success, string message)> CreateNotificationAsync(
            string code, string name, string controller, string action, int order,
            string? permissionCode, bool isActive, string employeeId)
        {
            code = (code ?? "").Trim();
            name = (name ?? "").Trim();
            controller = (controller ?? "").Trim();
            action = (action ?? "").Trim();
            if (string.IsNullOrEmpty(code)) return (false, "Notification code is required.");
            if (string.IsNullOrEmpty(name)) return (false, "Notification name is required.");
            if (string.IsNullOrEmpty(controller)) return (false, "Controller is required.");
            if (string.IsNullOrEmpty(action)) return (false, "Action is required.");

            if (_s1context.MasNotification.Any(n => n.notification_code == code))
                return (false, $"Notification code '{code}' already exists.");

            var employeeName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

            _s1context.MasNotification.Add(new MasNotificationModel
            {
                notification_code = code,
                notification_name = name,
                notification_controller = controller,
                notification_action = action,
                notification_order = order,
                permission_code = string.IsNullOrWhiteSpace(permissionCode) ? null : permissionCode,
                notification_is_active = isActive,
                created_by = employeeName,
                created_date = DateTimeHelper.NowUnspecified
            });

            await _s1context.SaveChangesAsync();
            return (true, "Notification created.");
        }
    }
}
