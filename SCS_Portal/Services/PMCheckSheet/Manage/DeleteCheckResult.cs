using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> DeleteCheckResultAsync(int checkResultId, string employeeId)
        {
            var result = await _s1context.MasCheckResult.FirstOrDefaultAsync(r => r.check_result_id == checkResultId);
            if (result == null)
                return (false, "Check result not found.");

            // Symbols already recorded on submitted sheets must survive for history — deactivate instead.
            var inUse = await _s1context.TrnCheckSheetDetail.AsNoTracking()
                .AnyAsync(d => d.check_sheet_detail_result == result.check_result_symbol);
            if (inUse)
            {
                if (!result.check_result_isactive)
                    return (false, "This symbol is already inactive. It cannot be deleted because it is used in submitted check sheets.");

                result.check_result_isactive = false;
                result.modified_by = employeeId;
                result.modified_date = DateTime.Now;
                await _s1context.SaveChangesAsync();
                return (true, "This symbol is used in submitted check sheets, so it was deactivated instead of deleted.");
            }

            _s1context.MasCheckResult.Remove(result);
            await _s1context.SaveChangesAsync();
            return (true, "Check result deleted.");
        }
    }
}
