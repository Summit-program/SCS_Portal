namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> DeleteScrapReasonAsync(int id)
        {
            var entry = await _s1context.MasScrapReason.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            _s1context.MasScrapReason.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "ลบข้อมูลสำเร็จ");
        }
    }
}
