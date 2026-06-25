using SCS_Portal.Constants;

namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        // Code is the stable key (referenced by responsibles + menu rows) — not editable here.
        public async Task<(bool success, string message)> UpdateNotificationAsync(
            int id, string name, string controller, string action, int order,
            string? permissionCode, bool isActive, string employeeId)
        {
            name = (name ?? "").Trim();
            controller = (controller ?? "").Trim();
            action = (action ?? "").Trim();
            if (string.IsNullOrEmpty(name)) return (false, "Notification name is required.");
            if (string.IsNullOrEmpty(controller)) return (false, "Controller is required.");
            if (string.IsNullOrEmpty(action)) return (false, "Action is required.");

            var entry = await _s1context.MasNotification.FindAsync(id);
            if (entry == null) return (false, "Notification not found.");

            entry.notification_name = name;
            entry.notification_controller = controller;
            entry.notification_action = action;
            entry.notification_order = order;
            entry.permission_code = string.IsNullOrWhiteSpace(permissionCode) ? null : permissionCode;
            entry.notification_is_active = isActive;
            entry.modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId);
            entry.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "Notification updated.");
        }
    }
}
