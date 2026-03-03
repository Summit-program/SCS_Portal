using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SaveModuleOrderAsync(List<ModuleOrderItem> items)
        {
            foreach (var item in items)
            {
                var row = await _s1context.MasMenuModule.FindAsync(item.menu_module_id);
                if (row != null) row.menu_module_sort_order = item.sort_order;
            }
            await _s1context.SaveChangesAsync();
            return (true, "Order saved.");
        }
    }
}
