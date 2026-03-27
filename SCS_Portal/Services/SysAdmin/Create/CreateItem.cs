using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> CreateItemAsync(int moduleId, string label, string controller, string view, string? permCode, string? notification, int sortOrder, string? icon, bool isShowInHandheld, string empId)
        {
            var name = await GetEmployeeNameAsync(empId);
            _s1context.MasMenuItem.Add(new MasMenuItemModel
            {
                menu_module_id = moduleId,
                menu_item_label = label,
                menu_item_controller = controller,
                menu_item_view = view,
                menu_item_permission_code = string.IsNullOrWhiteSpace(permCode) ? null : permCode,
                menu_item_notification = string.IsNullOrWhiteSpace(notification) ? null : notification,
                menu_item_sort_order = sortOrder,
                menu_item_icon = string.IsNullOrWhiteSpace(icon) ? null : icon,
                menu_item_is_show_in_handheld = isShowInHandheld,
                created_by = name,
                created_date = DateTimeHelper.NowUnspecified
            });
            await _s1context.SaveChangesAsync();
            return (true, "Item created.");
        }
    }
}
