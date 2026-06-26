using SCS_Portal.Models.Permission;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public interface INotificationAdminService
    {
        // Notifications
        List<MasNotificationModel> GetAllNotifications();
        List<MasPermissionModel> GetPermissionOptions();
        Task<(bool success, string message)> CreateNotificationAsync(string code, string name, string controller, string action, int order, string? permissionCode, bool isActive, string employeeId);
        Task<(bool success, string message)> UpdateNotificationAsync(int id, string name, string controller, string action, int order, string? permissionCode, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteNotificationAsync(int id);

        // Responsibles
        List<NotificationResponsibleRowVM> GetAllResponsibles();
        List<MasNotificationModel> GetNotificationOptions();
        List<EmployeeSearchResultVM> SearchEmployee(string q);
        Task<(bool success, string message)> AddResponsibleAsync(string notificationCode, decimal personID, string employeeId);
        Task<(bool success, string message)> RemoveResponsibleAsync(int id);

        // Responsibles by department
        List<NotificationDeptResponsibleRowVM> GetAllDeptResponsibles();
        List<DeptOptionVM> GetDeptOptions();
        Task<(bool success, string message)> AddDeptResponsibleAsync(string notificationCode, string cmb2code, string employeeId);
        Task<(bool success, string message)> RemoveDeptResponsibleAsync(int id);
    }
}
