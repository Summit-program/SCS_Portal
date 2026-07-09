using SCS_Portal.Constants;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> UpdateModuleAsync(int id, string label, string icon, int sortOrder, string? notification, bool isActive, int? parentId, string empId)
        {
            var module = await _s1context.MasMenuModule.FindAsync(id);
            if (module == null) return (false, "Module not found.");

            // Keep nesting exactly one level deep and acyclic.
            if (parentId.HasValue)
            {
                if (parentId.Value == id) return (false, "A module cannot be its own parent.");
                var parent = await _s1context.MasMenuModule.FindAsync(parentId.Value);
                if (parent == null) return (false, "Parent module not found.");
                if (parent.menu_parent_module_id != null)
                    return (false, "A module can only nest one level deep (the parent must be a top-level module).");
                if (_s1context.MasMenuModule.Any(m => m.menu_parent_module_id == id))
                    return (false, "This module has sub-modules, so it can't be nested under another module.");
            }

            var emp_name = await GetEmployeeNameAsync(empId);

            module.menu_module_label = label;
            module.menu_module_icon = icon;
            module.menu_parent_module_id = parentId;
            module.menu_module_sort_order = sortOrder;
            module.menu_module_notification = string.IsNullOrWhiteSpace(notification) ? null : notification;
            module.menu_module_isactive = isActive;
            module.modified_by = emp_name;
            module.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "Module updated.");
        }
    }
}
