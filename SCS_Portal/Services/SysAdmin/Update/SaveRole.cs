using SCS_Portal.Models.Permission;
using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SaveRoleAsync(int? roleId, string roleName, bool isActive, string empId)
        {
            var emp_name = await GetEmployeeNameAsync(empId);

            if (roleId.HasValue && roleId > 0)
            {
                var role = await _s1context.MasRole.FindAsync(roleId.Value);
                if (role == null) return (false, "Role not found.");
                role.role_name = roleName;
                role.role_isactive = isActive;
                role.modified_by = emp_name;
                role.modified_date = DateTimeHelper.NowUnspecified;
            }
            else
            {
                _s1context.MasRole.Add(new MasRoleModel
                {
                    role_name = roleName,
                    role_isactive = isActive,
                    created_by = emp_name,
                    created_date = DateTimeHelper.NowUnspecified
                });
            }

            await _s1context.SaveChangesAsync();
            return (true, "Role saved.");
        }
    }
}
