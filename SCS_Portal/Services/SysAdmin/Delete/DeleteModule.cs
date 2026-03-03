namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> DeleteModuleAsync(int id)
        {
            var hasItems = _s1context.MasMenuItem.Any(i => i.menu_module_id == id);
            if (hasItems) return (false, "Cannot delete: module has menu items. Delete items first.");

            var module = await _s1context.MasMenuModule.FindAsync(id);
            if (module == null) return (false, "Module not found.");

            _s1context.MasMenuModule.Remove(module);
            await _s1context.SaveChangesAsync();
            return (true, "Module deleted.");
        }
    }
}
