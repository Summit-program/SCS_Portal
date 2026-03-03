namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> DeleteItemAsync(int id)
        {
            var item = await _s1context.MasMenuItem.FindAsync(id);
            if (item == null) return (false, "Item not found.");

            _s1context.MasMenuItem.Remove(item);
            await _s1context.SaveChangesAsync();
            return (true, "Item deleted.");
        }
    }
}
