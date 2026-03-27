using SCS_Portal.Constants;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> UpdateModuleAsync(int id, string label, string icon, int sortOrder, string? notification, bool isActive, bool isShowInHandheld, string empId)
        {
            var module = await _s1context.MasMenuModule.FindAsync(id);
            if (module == null) return (false, "Module not found.");

            var emp_name = await GetEmployeeNameAsync(empId);

            module.menu_module_label = label;
            module.menu_module_icon = icon;
            module.menu_module_sort_order = sortOrder;
            module.menu_module_notification = string.IsNullOrWhiteSpace(notification) ? null : notification;
            module.menu_module_isactive = isActive;
            module.menu_module_is_show_in_handheld = isShowInHandheld;
            module.modified_by = emp_name;
            module.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "Module updated.");
        }
    }
}
