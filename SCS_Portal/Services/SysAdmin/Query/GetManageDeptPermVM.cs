using SCS_Portal.Helpers;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public ManageDeptPermVM GetManageDeptPermVM()
        {
            var permissions = _s1context.MasPermission
                .Where(p => p.permission_isactive)
                .OrderBy(p => p.menu_module_label)
                .ThenBy(p => p.permission_name)
                .ToList();

            var groups = permissions
                .GroupBy(p => p.menu_module_label ?? "Other")
                .Select(g => new PermissionGroupVM
                {
                    Label = g.Key,
                    Permissions = g.ToList()
                }).ToList();

            // All departments from Tiger, keyed by Cmb2ID-as-string (matches the resolver's dept_id).
            var allDepts = _tigercontext.PNM_Dept
                .Where(d => d.deptCode != null)
                .ToList()
                .Select(d => new DeptOptionVM
                {
                    DeptId      = ((long)d.deptID).ToString(),
                    Cmb2Code    = d.deptCode ?? string.Empty,
                    DeptDisplay = DeptCodeHelper.Strip(d.deptCode),
                    DeptName    = d.deptName ?? string.Empty
                })
                .OrderBy(d => d.DeptDisplay)
                .ToList();
            var deptByKey = allDepts.ToDictionary(d => d.DeptId);

            // Departments that already have at least one override.
            var overridesByDept = _s1context.MasDepartmentPermission
                .GroupBy(dp => dp.dept_id)
                .Select(g => new
                {
                    DeptId     = g.Key,
                    GrantCount = g.Count(x => x.is_allow),
                    DenyCount  = g.Count(x => !x.is_allow)
                }).ToList();

            var deptsWithOverrides = overridesByDept
                .Select(x =>
                {
                    deptByKey.TryGetValue(x.DeptId, out var d);
                    return new DeptWithOverridesVM
                    {
                        DeptId      = x.DeptId,
                        Cmb2Code    = d?.Cmb2Code ?? x.DeptId,
                        DeptDisplay = d?.DeptDisplay ?? x.DeptId,
                        DeptName    = d?.DeptName ?? string.Empty,
                        GrantCount  = x.GrantCount,
                        DenyCount   = x.DenyCount
                    };
                })
                .OrderBy(x => x.DeptDisplay)
                .ToList();

            return new ManageDeptPermVM
            {
                Groups = groups,
                DeptsWithOverrides = deptsWithOverrides,
                AllDepts = allDepts
            };
        }

        public Dictionary<string, string> GetDeptPermissions(string deptId)
        {
            if (string.IsNullOrWhiteSpace(deptId)) return new();

            return _s1context.MasDepartmentPermission
                .Where(dp => dp.dept_id == deptId)
                .ToDictionary(
                    dp => dp.permission_code,
                    dp => dp.is_allow ? "grant" : "deny"
                );
        }
    }
}
