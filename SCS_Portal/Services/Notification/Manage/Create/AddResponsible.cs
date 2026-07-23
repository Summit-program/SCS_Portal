using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public async Task<(bool success, string message)> AddResponsibleAsync(
            string notificationCode, decimal personID, string employeeId)
        {
            notificationCode = (notificationCode ?? "").Trim();
            if (string.IsNullOrEmpty(notificationCode)) return (false, "Notification is required.");
            if (personID <= 0) return (false, "Please select a person.");

            if (!_s1context.MasNotification.Any(n => n.notification_code == notificationCode))
                return (false, "Notification not found.");

            if (_s1context.MasNotificationResponsible.Any(r =>
                    r.notification_code == notificationCode && r.personID == personID))
                return (false, "This person is already responsible for that notification.");

            _s1context.MasNotificationResponsible.Add(new MasNotificationResponsibleModel
            {
                notification_code = notificationCode,
                personID = personID,
                notification_responsible_is_active = true,
                created_by = await _employeeLookup.GetEmployeeNameAsync(employeeId),
                created_date = DateTimeHelper.NowUnspecified
            });

            await _s1context.SaveChangesAsync();
            return (true, "Responsible person added.");
        }
    }
}
