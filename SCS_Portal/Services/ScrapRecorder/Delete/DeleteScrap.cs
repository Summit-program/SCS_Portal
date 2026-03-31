namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> DeleteScrapAsync(int id)
        {
            var entry = await _s1context.TrnScrap.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            DeleteScrapImage(entry.scrap_image_entry);
            DeleteScrapImage(entry.scrap_image_checker);

            _s1context.TrnScrap.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "ลบข้อมูลสำเร็จ");
        }

        private void DeleteScrapImage(string? relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return;
            var disk = Path.Combine(@"D:\S1_Images", relativePath.TrimStart('/').Substring("Images/".Length));
            if (File.Exists(disk)) File.Delete(disk);
        }
    }
}
