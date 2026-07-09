using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class ManageCheckResultRow
    {
        public int check_result_id { get; set; }
        public string check_result_symbol { get; set; } = string.Empty;
        public string? check_result_name { get; set; }
        public string? check_result_desc { get; set; }
        public bool? check_result_can_produce { get; set; }
        public int? check_result_sort_order { get; set; }
        public bool check_result_isactive { get; set; }
        public bool in_use { get; set; } // symbol appears on a submitted sheet → delete becomes deactivate
    }

    public partial class PMCheckSheetService
    {
        public async Task<List<ManageCheckResultRow>> GetManageCheckResultsAsync()
        {
            var results = await _s1context.MasCheckResult.AsNoTracking()
                .OrderBy(r => r.check_result_sort_order)
                .ToListAsync();

            // Details store the symbol string itself, not the result id.
            var usedSymbols = await _s1context.TrnCheckSheetDetail.AsNoTracking()
                .Where(d => d.check_sheet_detail_result != null)
                .Select(d => d.check_sheet_detail_result!)
                .Distinct()
                .ToListAsync();
            var usedSet = usedSymbols.ToHashSet();

            return results.Select(r => new ManageCheckResultRow
            {
                check_result_id = r.check_result_id,
                check_result_symbol = r.check_result_symbol,
                check_result_name = r.check_result_name,
                check_result_desc = r.check_result_desc,
                check_result_can_produce = r.check_result_can_produce,
                check_result_sort_order = r.check_result_sort_order,
                check_result_isactive = r.check_result_isactive,
                in_use = usedSet.Contains(r.check_result_symbol)
            }).ToList();
        }
    }
}
