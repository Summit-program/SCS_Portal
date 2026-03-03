namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> DeletePermissionAsync(string permCode)
        {
            if (_s1context.MasRolePermission.Any(rp => rp.permission_code == permCode))
                return (false, "Cannot delete: permission is assigned to one or more roles.");

            if (_s1context.MasMenuItem.Any(i => i.menu_item_permission_code == permCode))
                return (false, "Cannot delete: permission is used by one or more menu items.");

            var perm = await _s1context.MasPermission.FindAsync(permCode);
            if (perm == null) return (false, "Permission not found.");

            _s1context.MasPermission.Remove(perm);
            await _s1context.SaveChangesAsync();
            return (true, "Permission deleted.");
        }
    }
}
