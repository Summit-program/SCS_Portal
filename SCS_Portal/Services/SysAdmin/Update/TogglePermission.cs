using SCS_Portal.Models.Permission;
using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> TogglePermissionAsync(int roleId, string permissionCode, bool isAllowed, string empId)
        {
            var name = await GetEmployeeNameAsync(empId);
            var existing = await _s1context.MasRolePermission.FindAsync(roleId, permissionCode);

            if (existing == null)
            {
                _s1context.MasRolePermission.Add(new MasRolePermissionModel
                {
                    role_id = roleId,
                    permission_code = permissionCode,
                    is_allowed = isAllowed,
                    created_by = name,
                    created_date = DateTimeHelper.NowUnspecified
                });
            }
            else
            {
                existing.is_allowed = isAllowed;
                existing.modified_by = name;
                existing.modified_date = DateTimeHelper.NowUnspecified;
            }

            await _s1context.SaveChangesAsync();
            return (true, "Permission updated.");
        }
    }
}
