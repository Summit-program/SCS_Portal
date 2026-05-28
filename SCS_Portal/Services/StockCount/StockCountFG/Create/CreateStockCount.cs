using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Odoo;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public partial class StockCountFGService
    {
        public async Task<(bool success, string message)> CreateStockCountAsync(TrnStockCountModel req, string employeeId)
        {
            try
            {
                if (req.stock_count_tag.HasValue && req.stock_count_tag < 0)
                    return (false, "Tag cannot be negative.");
                if (req.stock_count_qty.HasValue && req.stock_count_qty < 0)
                    return (false, "Qty cannot be negative.");
                if (req.stock_count_box_qty.HasValue && req.stock_count_box_qty < 0)
                    return (false, "Box qty cannot be negative.");
                if (req.stock_count_leftover.HasValue && req.stock_count_leftover < 0)
                    return (false, "Leftover cannot be negative.");

                if (req.stock_count_tag.HasValue && await _s1context.TrnStockCount.AnyAsync(r => r.stock_count_tag == req.stock_count_tag.Value))
                    return (false, $"Tag {req.stock_count_tag} already exists.");

                _s1context.TrnStockCount.Add(new TrnStockCountModel
                {
                    stock_count_tag          = req.stock_count_tag,
                    stock_count_default_code = req.stock_count_default_code,
                    stock_count_part_name    = req.stock_count_part_name,
                    stock_count_location     = req.stock_count_location,
                    stock_count_lot          = req.stock_count_lot,
                    stock_count_qty          = req.stock_count_qty,
                    stock_count_box_qty      = req.stock_count_box_qty,
                    stock_count_package_type = req.stock_count_package_type,
                    stock_count_size         = req.stock_count_size,
                    stock_count_color        = req.stock_count_color,
                    stock_count_leftover     = req.stock_count_leftover,
                    stock_count_remark       = string.IsNullOrWhiteSpace(req.stock_count_remark) ? null : req.stock_count_remark,
                    created_by   = await _employeeLookup.GetEmployeeNameAsync(employeeId),
                    created_date = DateTimeHelper.NowUnspecified
                });
                await _s1context.SaveChangesAsync();
                return (true, "Created successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
