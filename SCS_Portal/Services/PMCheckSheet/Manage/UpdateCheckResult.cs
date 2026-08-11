using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class UpdateCheckResultRequest
    {
        public int check_result_id { get; set; }
        public string check_result_symbol { get; set; } = string.Empty;
        public string? check_result_name { get; set; }
        public string? check_result_desc { get; set; }
        public bool? check_result_can_produce { get; set; }
        public int? check_result_sort_order { get; set; }
        public bool check_result_isactive { get; set; } = true;
    }

    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> UpdateCheckResultAsync(UpdateCheckResultRequest request, string employeeId)
        {
            var symbol = request.check_result_symbol?.Trim();
            if (string.IsNullOrEmpty(symbol))
                return (false, "Symbol is required.");

            var result = await _s1context.MasCheckResult.FirstOrDefaultAsync(r => r.check_result_id == request.check_result_id);
            if (result == null)
                return (false, "Check result not found.");

            if (symbol != result.check_result_symbol)
            {
                // Sheet details reference the symbol string — changing it would orphan old answers.
                var inUse = await _s1context.TrnCheckSheetDetail.AsNoTracking()
                    .AnyAsync(d => d.check_sheet_detail_result == result.check_result_symbol);
                if (inUse)
                    return (false, $"Symbol \"{result.check_result_symbol}\" is used in submitted check sheets and cannot be changed. You can still edit its name and description, or deactivate it and create a new symbol.");

                var duplicate = await _s1context.MasCheckResult.AsNoTracking()
                    .AnyAsync(r => r.check_result_symbol == symbol && r.check_result_id != request.check_result_id);
                if (duplicate)
                    return (false, $"Symbol \"{symbol}\" already exists.");
            }

            result.check_result_symbol = symbol;
            result.check_result_name = string.IsNullOrWhiteSpace(request.check_result_name) ? null : request.check_result_name.Trim();
            result.check_result_desc = string.IsNullOrWhiteSpace(request.check_result_desc) ? null : request.check_result_desc.Trim();
            result.check_result_can_produce = request.check_result_can_produce;
            result.check_result_sort_order = request.check_result_sort_order;
            result.check_result_isactive = request.check_result_isactive;
            result.modified_by = employeeId;
            result.modified_date = DateTime.Now;
            await _s1context.SaveChangesAsync();

            return (true, "Check result updated.");
        }
    }
}
