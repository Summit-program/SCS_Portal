using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Odoo;

namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public partial class StockCountWipService
    {
        public async Task<(bool success, string message)> UpdateStockCountWipAsync(TrnStockCountWipModel req, string employeeId)
        {
            try
            {
                if (req.stock_count_wip_tag < 0)
                    return (false, "Tag cannot be negative.");
                if (req.stock_count_wip_qty < 0)
                    return (false, "Qty cannot be negative.");

                var record = await _s1context.TrnStockCountWip.FindAsync(req.stock_count_wip_id);
                if (record == null)
                    return (false, "Record not found.");

                if (await _s1context.TrnStockCountWip.AnyAsync(r => r.stock_count_wip_tag == req.stock_count_wip_tag && r.stock_count_wip_id != req.stock_count_wip_id))
                    return (false, $"Tag {req.stock_count_wip_tag} already exists.");

                record.stock_count_wip_tag    = req.stock_count_wip_tag;
                record.stock_count_wip_item   = req.stock_count_wip_item;
                record.stock_count_wip_qty    = req.stock_count_wip_qty;
                record.stock_count_wip_lot    = req.stock_count_wip_lot;
                record.stock_count_wip_mo     = string.IsNullOrWhiteSpace(req.stock_count_wip_mo) ? null : req.stock_count_wip_mo;
                record.stock_count_wip_remark = string.IsNullOrWhiteSpace(req.stock_count_wip_remark) ? null : req.stock_count_wip_remark;
                record.modified_by   = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                record.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                return (true, "Updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
