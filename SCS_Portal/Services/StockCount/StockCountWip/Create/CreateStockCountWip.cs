using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Odoo;

namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public partial class StockCountWipService
    {
        public async Task<(bool success, string message)> CreateStockCountWipAsync(TrnStockCountWipModel req, string employeeId)
        {
            try
            {
                if (req.stock_count_wip_tag < 0)
                    return (false, "Tag cannot be negative.");
                if (req.stock_count_wip_qty < 0)
                    return (false, "Qty cannot be negative.");

                if (await _s1context.TrnStockCountWip.AnyAsync(r => r.stock_count_wip_tag == req.stock_count_wip_tag))
                    return (false, $"Tag {req.stock_count_wip_tag} already exists.");

                _s1context.TrnStockCountWip.Add(new TrnStockCountWipModel
                {
                    stock_count_wip_tag    = req.stock_count_wip_tag,
                    stock_count_wip_item   = req.stock_count_wip_item,
                    stock_count_wip_qty    = req.stock_count_wip_qty,
                    stock_count_wip_lot    = req.stock_count_wip_lot,
                    stock_count_wip_mo     = string.IsNullOrWhiteSpace(req.stock_count_wip_mo) ? null : req.stock_count_wip_mo,
                    stock_count_wip_remark = string.IsNullOrWhiteSpace(req.stock_count_wip_remark) ? null : req.stock_count_wip_remark,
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
