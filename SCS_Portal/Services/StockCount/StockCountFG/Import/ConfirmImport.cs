using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Odoo;
using System.Text.Json;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public partial class StockCountFGService
    {
        public async Task<(bool success, int imported, int skipped, string message)> ConfirmImportAsync(string rows, string employeeId)
        {
            try
            {
                var rowList = JsonSerializer.Deserialize<List<StockCountImportRow>>(rows,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (rowList == null || rowList.Count == 0)
                    return (false, 0, 0, "No rows to import.");

                var allTags = rowList.Select(r => r.Tag).Distinct().ToList();
                var existingTags = (await _s1context.TrnStockCount
                    .Where(r => r.stock_count_tag.HasValue && allTags.Contains(r.stock_count_tag!.Value))
                    .Select(r => r.stock_count_tag!.Value)
                    .ToListAsync()).ToHashSet();

                var newRows = rowList.Where(r => !existingTags.Contains(r.Tag)).ToList();
                if (newRows.Count == 0)
                    return (false, 0, 0, "All rows already exist. Nothing to import.");

                var employeeName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                _s1context.TrnStockCount.AddRange(newRows.Select(r => new TrnStockCountModel
                {
                    stock_count_tag          = r.Tag,
                    stock_count_default_code = r.DefaultCode,
                    stock_count_part_name    = r.PartName,
                    stock_count_location     = r.Location,
                    stock_count_lot          = r.Lot,
                    stock_count_qty          = r.Qty,
                    stock_count_box_qty      = r.BoxQty,
                    stock_count_package_type = r.PackageType,
                    stock_count_size         = r.Size,
                    stock_count_color        = r.Color,
                    stock_count_leftover     = r.Leftover,
                    created_by   = employeeName,
                    created_date = now
                }));
                await _s1context.SaveChangesAsync();

                return (true, newRows.Count, rowList.Count - newRows.Count, "");
            }
            catch (Exception ex)
            {
                return (false, 0, 0, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
