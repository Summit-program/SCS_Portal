using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public ManageMenuVM GetManageMenuVM()
        {
            return new ManageMenuVM
            {
                Modules = _s1context.MasMenuModule
                    .OrderBy(m => m.menu_module_sort_order)
                    .ToList(),
                Items = _s1context.MasMenuItem
                    .Include(i => i.Module)
                    .OrderBy(i => i.Module!.menu_module_sort_order)
                    .ThenBy(i => i.menu_item_sort_order)
                    .ToList(),
                Permissions = _s1context.MasPermission
                    .Where(p => p.permission_isactive)
                    .ToList(),
                Notifications = _s1context.MasNotification
                    .Where(n => n.notification_is_active)
                    .OrderBy(n => n.notification_code)
                    .ToList()
            };
        }
    }
}
