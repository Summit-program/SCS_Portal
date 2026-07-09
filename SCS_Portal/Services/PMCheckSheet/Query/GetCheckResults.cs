using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CheckResultDto
    {
        public string symbol { get; set; } = string.Empty;
        public string? name { get; set; }
        public bool? can_produce { get; set; }
    }

    public partial class PMCheckSheetService
    {
        public async Task<List<CheckResultDto>> GetCheckResultsAsync()
        {
            return await _s1context.MasCheckResult.AsNoTracking()
                .Where(r => r.check_result_isactive)
                .OrderBy(r => r.check_result_sort_order)
                .Select(r => new CheckResultDto
                {
                    symbol = r.check_result_symbol,
                    name = r.check_result_name,
                    can_produce = r.check_result_can_produce
                })
                .ToListAsync();
        }
    }
}
