using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SavePermissionsAsync(List<RolePermissionSaveItem> items, string empId)
        {
            var name = await GetEmployeeNameAsync(empId);
            _s1context.MasRolePermission.RemoveRange(_s1context.MasRolePermission.ToList());
            foreach (var item in items)
            {
                _s1context.MasRolePermission.Add(new MasRolePermissionModel
                {
                    role_id = item.role_id,
                    permission_code = item.permission_code,
                    is_allowed = true,
                    created_by = name,
                    created_date = DateTime.Now
                });
            }
            await _s1context.SaveChangesAsync();

            // Invalidate permission cache for all users — next request reloads from DB
            var current = _cache.GetOrCreate(Controllers.BaseController.PermVersionKey, e =>
            {
                e.Priority = CacheItemPriority.NeverRemove;
                return 0;
            });
            _cache.Set(Controllers.BaseController.PermVersionKey, current + 1,
                new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });

            return (true, "Permissions saved.");
        }
    }
}
