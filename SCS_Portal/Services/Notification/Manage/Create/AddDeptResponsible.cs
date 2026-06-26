using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public async Task<(bool success, string message)> AddDeptResponsibleAsync(
            string notificationCode, string cmb2code, string employeeId)
        {
            notificationCode = (notificationCode ?? "").Trim();
            cmb2code = (cmb2code ?? "").Trim();
            if (string.IsNullOrEmpty(notificationCode)) return (false, "Notification is required.");
            if (string.IsNullOrEmpty(cmb2code)) return (false, "Please select a department.");

            if (!_s1context.MasNotification.Any(n => n.notification_code == notificationCode))
                return (false, "Notification not found.");

            if (!_tigercontext.PNM_Dept.Any(d => d.deptCode == cmb2code))
                return (false, "Department not found.");

            if (_s1context.MasNotificationResponsibleDept.Any(r =>
                    r.notification_code == notificationCode && r.cmb2code == cmb2code))
                return (false, "This department is already responsible for that notification.");

            _s1context.MasNotificationResponsibleDept.Add(new MasNotificationResponsibleDeptModel
            {
                notification_code = notificationCode,
                cmb2code = cmb2code,
                notification_responsible_is_active = true,
                created_by = await _employeeLookup.GetEmployeeNameAsync(employeeId),
                created_date = DateTimeHelper.NowUnspecified
            });

            await _s1context.SaveChangesAsync();
            return (true, "Responsible department added.");
        }
    }
}
