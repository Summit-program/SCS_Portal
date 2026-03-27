using SCS_Portal.Constants;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> UpdateItemAsync(int id, int moduleId, string label, string controller, string view, string? permCode, string? notification, int sortOrder, string? icon, bool isShowInHandheld, string empId)
        {
            var item = await _s1context.MasMenuItem.FindAsync(id);
            if (item == null) return (false, "Item not found.");

            var name = await GetEmployeeNameAsync(empId);
            item.menu_module_id = moduleId;
            item.menu_item_label = label;
            item.menu_item_controller = controller;
            item.menu_item_view = view;
            item.menu_item_permission_code = string.IsNullOrWhiteSpace(permCode) ? null : permCode;
            item.menu_item_notification = string.IsNullOrWhiteSpace(notification) ? null : notification;
            item.menu_item_sort_order = sortOrder;
            item.menu_item_icon = string.IsNullOrWhiteSpace(icon) ? null : icon;
            item.menu_item_is_show_in_handheld = isShowInHandheld;
            item.modified_by = name;
            item.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "Item updated.");
        }
    }
}
