using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> DeleteCheckSheetAsync(int checkSheetId)
        {
            var checkSheet = await _s1context.TrnCheckSheet.FirstOrDefaultAsync(t => t.check_sheet_id == checkSheetId);
            if (checkSheet == null) return (false, "ไม่พบข้อมูล");

            if (checkSheet.check_sheet_status != "pending")
                return (false, "รายการนี้ถูกตรวจไปแล้ว ไม่สามารถลบได้");

            var details = await _s1context.TrnCheckSheetDetail
                .Where(d => d.check_sheet_id == checkSheetId)
                .ToListAsync();

            var photoPaths = details.Select(d => d.check_sheet_detail_image).ToList();

            // Two saves in one transaction: EF has no configured relationship between these
            // tables, so a single batch may delete the header before its details and trip
            // FK_TrnCheckSheetDetail_Sheet.
            await using var tx = await _s1context.Database.BeginTransactionAsync();
            _s1context.TrnCheckSheetDetail.RemoveRange(details);
            await _s1context.SaveChangesAsync();
            _s1context.TrnCheckSheet.Remove(checkSheet);
            await _s1context.SaveChangesAsync();
            await tx.CommitAsync();

            // Photos come off disk only after the DB delete commits — a failed delete keeps the
            // record AND its photos intact. Reference images (MasCheckItemImage) are never touched.
            foreach (var path in photoPaths)
                DeleteInspectionPhoto(path);

            return (true, "ลบ Check Sheet สำเร็จ");
        }
    }
}
