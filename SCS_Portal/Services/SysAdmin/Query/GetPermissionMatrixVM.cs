using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public PermissionMatrixVM GetPermissionMatrixVM()
        {
            var roles = _s1context.MasRole
                .Where(r => r.role_isactive)
                .OrderBy(r => r.role_id)
                .ToList();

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

            var allowedKeys = _s1context.MasRolePermission
                .Where(rp => rp.is_allowed)
                .Select(rp => rp.role_id + "_" + rp.permission_code)
                .ToHashSet();

            var allPermissions = _s1context.MasPermission
                .OrderBy(p => p.menu_module_label)
                .ThenBy(p => p.permission_name)
                .ToList();

            var menuModuleLabels = _s1context.MasMenuModule
                .OrderBy(m => m.menu_module_sort_order)
                .Select(m => m.menu_module_label)
                .ToList();

            return new PermissionMatrixVM
            {
                Roles = roles,
                Groups = groups,
                AllowedKeys = allowedKeys,
                AllPermissions = allPermissions,
                MenuModuleLabels = menuModuleLabels
            };
        }
    }
}
