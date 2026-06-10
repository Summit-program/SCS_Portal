namespace SCS_Portal.Services.RPA_CS
{
    public partial class RpaCSPromptService
    {
        public async Task<(bool success, string message)> DeleteAsync(int id)
        {
            var entry = await _s1context.MasRpaCSPrompt.FindAsync(id);
            if (entry == null) return (false, "Record not found.");

            _s1context.MasRpaCSPrompt.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "Deleted successfully.");
        }
    }
}
