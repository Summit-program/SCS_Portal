using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CreateCheckResultRequest
    {
        public string check_result_symbol { get; set; } = string.Empty;
        public string? check_result_name { get; set; }
        public string? check_result_desc { get; set; }
        public bool? check_result_can_produce { get; set; }
        public int? check_result_sort_order { get; set; }
        public bool check_result_isactive { get; set; } = true;
    }

    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> CreateCheckResultAsync(CreateCheckResultRequest request, string employeeId)
        {
            var symbol = request.check_result_symbol?.Trim();
            if (string.IsNullOrEmpty(symbol))
                return (false, "Symbol is required.");

            // Sheet details store the symbol string, so it must stay unique across all results.
            var duplicate = await _s1context.MasCheckResult.AsNoTracking()
                .AnyAsync(r => r.check_result_symbol == symbol);
            if (duplicate)
                return (false, $"Symbol \"{symbol}\" already exists.");

            _s1context.MasCheckResult.Add(new MasCheckResultModel
            {
                check_result_symbol = symbol,
                check_result_name = string.IsNullOrWhiteSpace(request.check_result_name) ? null : request.check_result_name.Trim(),
                check_result_desc = string.IsNullOrWhiteSpace(request.check_result_desc) ? null : request.check_result_desc.Trim(),
                check_result_can_produce = request.check_result_can_produce,
                check_result_sort_order = request.check_result_sort_order,
                check_result_isactive = request.check_result_isactive,
                created_by = employeeId,
                created_date = DateTime.Now
            });
            await _s1context.SaveChangesAsync();

            return (true, "Check result created.");
        }
    }
}
