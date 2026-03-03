namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> DeleteRoleAsync(int roleId)
        {
            var inUse = _s1context.MasAuthorize.Any(a => a.role_id == roleId);
            if (inUse) return (false, "Cannot delete: role is assigned to one or more users.");

            var role = await _s1context.MasRole.FindAsync(roleId);
            if (role == null) return (false, "Role not found.");

            // Remove role-permission assignments first to satisfy FK constraint
            var rolePerms = _s1context.MasRolePermission.Where(rp => rp.role_id == roleId).ToList();
            if (rolePerms.Any())
                _s1context.MasRolePermission.RemoveRange(rolePerms);

            _s1context.MasRole.Remove(role);
            await _s1context.SaveChangesAsync();
            return (true, "Role deleted.");
        }
    }
}
