namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> DeleteAuthorizeAsync(decimal personId)
        {
            var record = await _s1context.MasAuthorize.FindAsync(personId);
            if (record == null) return (false, "Record not found.");

            _s1context.MasAuthorize.Remove(record);
            await _s1context.SaveChangesAsync();
            return (true, "Authorization removed.");
        }
    }
}
