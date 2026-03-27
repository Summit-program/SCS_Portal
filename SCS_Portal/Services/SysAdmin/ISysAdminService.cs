using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public interface ISysAdminService
    {
        // ── Query ────────────────────────────────────────────────
        ManageMenuVM GetManageMenuVM();
        ManageAuthorizeVM GetManageAuthorizeVM();
        PermissionMatrixVM GetPermissionMatrixVM();
        List<MasRoleModel> GetRoles();
        List<EmployeeSearchResultVM> SearchEmployee(string q);

        // ── Module ───────────────────────────────────────────────
        Task<(bool success, string message)> CreateModuleAsync(string label, string icon, string? notification, bool isShowInHandheld, string empId);
        Task<(bool success, string message)> UpdateModuleAsync(int id, string label, string icon, int sortOrder, string? notification, bool isActive, bool isShowInHandheld, string empId);
        Task<(bool success, string message)> DeleteModuleAsync(int id);
        Task<(bool success, string message)> SaveModuleOrderAsync(List<ModuleOrderItem> items, string empId);

        // ── Item ─────────────────────────────────────────────────
        Task<(bool success, string message)> CreateItemAsync(int moduleId, string label, string controller, string view, string? permCode, string? notification, int sortOrder, string? icon, bool isShowInHandheld, string empId);
        Task<(bool success, string message)> UpdateItemAsync(int id, int moduleId, string label, string controller, string view, string? permCode, string? notification, int sortOrder, string? icon, bool isShowInHandheld, string empId);
        Task<(bool success, string message)> DeleteItemAsync(int id);
        Task<(bool success, string message)> SaveItemOrderAsync(List<ItemOrderItem> items, string empId);

        // ── Permissions ──────────────────────────────────────────
        Task<(bool success, string message)> TogglePermissionAsync(int roleId, string permissionCode, bool isAllowed, string empId);
        Task<(bool success, string message)> SavePermissionAsync(string permCode, string permName, string menuModuleLabel, string? description, bool isActive, string empId);
        Task<(bool success, string message)> DeletePermissionAsync(string permCode);

        // ── Role ─────────────────────────────────────────────────
        Task<(bool success, string message)> SaveRoleAsync(int? roleId, string roleName, bool isActive, string empId);
        Task<(bool success, string message)> DeleteRoleAsync(int roleId);

        // ── Authorize ────────────────────────────────────────────
        Task<(bool success, string message)> SaveAuthorizeAsync(string personCode, int roleId, string? email, string? emailGroup, bool isActive, string empId);
        Task<(bool success, string message)> DeleteAuthorizeAsync(decimal personId);
    }
}
