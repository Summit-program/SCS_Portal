using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> CreateModuleAsync(string label, string icon, string? notification, int? parentId, string empId)
        {
            // Nesting is exactly one level deep (big → small → items), so a parent must itself be top-level.
            if (parentId.HasValue)
            {
                var parent = await _s1context.MasMenuModule.FindAsync(parentId.Value);
                if (parent == null) return (false, "Parent module not found.");
                if (parent.menu_parent_module_id != null)
                    return (false, "A module can only nest one level deep (the parent must be a top-level module).");
            }

            var emp_name = await GetEmployeeNameAsync(empId);
            var nextSort = (_s1context.MasMenuModule.Max(m => (int?)m.menu_module_sort_order) ?? 0) + 1;

            _s1context.MasMenuModule.Add(new MasMenuModuleModel
            {
                menu_module_label = label,
                menu_module_icon = icon,
                menu_parent_module_id = parentId,
                menu_module_sort_order = nextSort,
                menu_module_notification = string.IsNullOrWhiteSpace(notification) ? null : notification,
                menu_module_isactive = true,
                created_by = emp_name,
                created_date = DateTimeHelper.NowUnspecified
            });
            await _s1context.SaveChangesAsync();
            return (true, "Module created.");
        }
    }
}
