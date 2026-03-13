using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SaveModuleOrderAsync(List<ModuleOrderItem> items, string empId)
        {
            var name = await GetEmployeeNameAsync(empId);
            foreach (var item in items)
            {
                var row = await _s1context.MasMenuModule.FindAsync(item.menu_module_id);
                if (row != null)
                {
                    row.menu_module_sort_order = item.sort_order;
                    row.modified_by = name;
                    row.modified_date = DateTimeHelper.NowUnspecified;
                }
            }
            await _s1context.SaveChangesAsync();
            return (true, "Order saved.");
        }
    }
}
