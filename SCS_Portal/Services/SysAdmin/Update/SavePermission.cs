namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SavePermissionAsync(
            string permCode, string permName, string menuModuleLabel,
            string? description, bool isActive)
        {
            var existing = await _s1context.MasPermission.FindAsync(permCode);
            if (existing != null)
            {
                existing.permission_name = permName;
                existing.menu_module_label = menuModuleLabel;
                existing.permission_description = description;
                existing.permission_isactive = isActive;
            }
            else
            {
                _s1context.MasPermission.Add(new Models.Shared.MasPermissionModel
                {
                    permission_code = permCode,
                    permission_name = permName,
                    menu_module_label = menuModuleLabel,
                    permission_description = description,
                    permission_isactive = isActive
                });
            }

            await _s1context.SaveChangesAsync();
            return (true, "Permission saved.");
        }
    }
}
