namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> UpdateScrapPrintStatusAsync(int scrapId, string employee_id)
        {
            try
            {
                var scrap = await _s1context.TrnScrap.FindAsync(scrapId);
                if (scrap == null)
                    return (false, "ไม่พบข้อมูล");

                scrap.scrap_print = true;
                scrap.modified_by = employee_id;
                scrap.modified_date = DateTime.Now;
                await _s1context.SaveChangesAsync();

                return (true, "อัพเดทสถานะสำเร็จ");
            }
            catch (Exception ex)
            {
                return (false, $"เกิดข้อผิดพลาด: {ex.Message}");
            }
        }
    }
}
