using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> ToggleDeptPermAsync(
            string deptId, string permissionCode, string state, string empId)
        {
            if (string.IsNullOrWhiteSpace(deptId)) return (false, "Department is required.");
            if (string.IsNullOrWhiteSpace(permissionCode)) return (false, "Permission is required.");

            // dept_id is the Cmb2ID rendered as an integer string (matches the resolver).
            // Resolve the full Tiger code (e.g. "06IT") for the denormalized label column.
            if (!decimal.TryParse(deptId, out var deptIdDec)) return (false, "Invalid department.");
            var cmb2code = _tigercontext.PNM_Dept
                .Where(d => d.deptID == deptIdDec)
                .Select(d => d.deptCode)
                .FirstOrDefault();
            if (cmb2code == null) return (false, "Department not found.");

            var name = await GetEmployeeNameAsync(empId);
            var existing = await _s1context.MasDepartmentPermission
                .FirstOrDefaultAsync(dp => dp.dept_id == deptId && dp.permission_code == permissionCode);

            if (state == "default")
            {
                if (existing != null)
                    _s1context.MasDepartmentPermission.Remove(existing);
            }
            else
            {
                var isAllow = state == "grant";
                if (existing == null)
                {
                    _s1context.MasDepartmentPermission.Add(new MasDepartmentPermissionModel
                    {
                        dept_id         = deptId,
                        cmb2code        = cmb2code,
                        permission_code = permissionCode,
                        is_allow        = isAllow,
                        created_by      = name,
                        created_date    = DateTimeHelper.NowUnspecified
                    });
                }
                else
                {
                    existing.is_allow      = isAllow;
                    existing.cmb2code      = cmb2code;
                    existing.modified_by   = name;
                    existing.modified_date = DateTimeHelper.NowUnspecified;
                }
            }

            await _s1context.SaveChangesAsync();
            return (true, "Saved.");
        }
    }
}
