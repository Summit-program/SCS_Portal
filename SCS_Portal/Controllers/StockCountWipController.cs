using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Odoo;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers
{
    public class StockCountWipController : BaseController
    {
        private readonly IDataTableService _dataTableService;

        public StockCountWipController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IDataTableService dataTableService)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
        }

        public IActionResult StockCountWip()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View("~/Views/Odoo/StockCountWip.cshtml");
        }

        public IActionResult StockCountWipDatatable(
            int page = 1,
            int pageSize = 10,
            string sortCol = "stock_count_wip_id",
            string sortDir = "desc",
            int? tag = null,
            string? item = null,
            string? lot = null,
            string? mo = null,
            string? createdBy = null,
            string? dateFrom = null,
            string? dateTo = null)
        {
            var query = _s1context.TrnStockCountWip.AsNoTracking();

            if (tag.HasValue)
                query = query.Where(r => r.stock_count_wip_tag == tag.Value);
            if (!string.IsNullOrWhiteSpace(item))
                query = query.Where(r => r.stock_count_wip_item.Contains(item));
            if (!string.IsNullOrWhiteSpace(lot))
                query = query.Where(r => r.stock_count_wip_lot.Contains(lot));
            if (!string.IsNullOrWhiteSpace(mo))
                query = query.Where(r => r.stock_count_wip_mo != null && r.stock_count_wip_mo.Contains(mo));
            if (!string.IsNullOrWhiteSpace(createdBy))
                query = query.Where(r => r.created_by != null && r.created_by.Contains(createdBy));
            if (!string.IsNullOrWhiteSpace(dateFrom) && DateTime.TryParse(dateFrom, out var fromDate))
                query = query.Where(r => r.created_date >= fromDate);
            if (!string.IsNullOrWhiteSpace(dateTo) && DateTime.TryParse(dateTo, out var toDate))
                query = query.Where(r => r.created_date < toDate.AddDays(1));

            var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);

            return Json(new
            {
                success = true,
                data = result.Data.Select(r => new
                {
                    r.stock_count_wip_id,
                    r.stock_count_wip_tag,
                    r.stock_count_wip_item,
                    r.stock_count_wip_qty,
                    r.stock_count_wip_lot,
                    r.stock_count_wip_mo,
                    r.stock_count_wip_remark,
                    r.created_by,
                    created_date = r.created_date.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    created_date_raw = r.created_date.ToString("yyyy-MM-dd HH:mm:ss")
                }),
                result.TotalCount,
                result.TotalPages,
                result.Page,
                result.PageSize
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStockCountWip(TrnStockCountWipModel req)
        {
            try
            {
                var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employeeId))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                if (await _s1context.TrnStockCountWip.AnyAsync(r => r.stock_count_wip_tag == req.stock_count_wip_tag))
                    return Json(new { success = false, message = $"Tag {req.stock_count_wip_tag} already exists." });

                var record = new TrnStockCountWipModel
                {
                    stock_count_wip_tag  = req.stock_count_wip_tag,
                    stock_count_wip_item = req.stock_count_wip_item,
                    stock_count_wip_qty  = req.stock_count_wip_qty,
                    stock_count_wip_lot  = req.stock_count_wip_lot,
                    stock_count_wip_mo     = string.IsNullOrWhiteSpace(req.stock_count_wip_mo) ? null : req.stock_count_wip_mo,
                    stock_count_wip_remark = string.IsNullOrWhiteSpace(req.stock_count_wip_remark) ? null : req.stock_count_wip_remark,
                    created_by   = await GetEmployeeNameAsync(employeeId),
                    created_date = DateTimeHelper.NowUnspecified
                };

                _s1context.TrnStockCountWip.Add(record);
                await _s1context.SaveChangesAsync();

                return Json(new { success = true, message = "Created successfully." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStockCountWip(TrnStockCountWipModel req)
        {
            try
            {
                var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employeeId))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var record = await _s1context.TrnStockCountWip.FindAsync(req.stock_count_wip_id);
                if (record == null)
                    return Json(new { success = false, message = "Record not found." });

                if (await _s1context.TrnStockCountWip.AnyAsync(r => r.stock_count_wip_tag == req.stock_count_wip_tag && r.stock_count_wip_id != req.stock_count_wip_id))
                    return Json(new { success = false, message = $"Tag {req.stock_count_wip_tag} already exists." });

                record.stock_count_wip_tag  = req.stock_count_wip_tag;
                record.stock_count_wip_item = req.stock_count_wip_item;
                record.stock_count_wip_qty  = req.stock_count_wip_qty;
                record.stock_count_wip_lot  = req.stock_count_wip_lot;
                record.stock_count_wip_mo     = string.IsNullOrWhiteSpace(req.stock_count_wip_mo) ? null : req.stock_count_wip_mo;
                record.stock_count_wip_remark = string.IsNullOrWhiteSpace(req.stock_count_wip_remark) ? null : req.stock_count_wip_remark;
                record.modified_by   = await GetEmployeeNameAsync(employeeId);
                record.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();

                return Json(new { success = true, message = "Updated successfully." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
            }
        }
    }
}
