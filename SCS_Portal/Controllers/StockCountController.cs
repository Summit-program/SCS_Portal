using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Odoo;
using SCS_Portal.Services.ServiceInterfaces;
using System.Text;
using System.Text.Json;

namespace SCS_Portal.Controllers
{
    public class StockCountController : BaseController
    {
        private readonly IDataTableService _dataTableService;
        private readonly IHttpClientFactory _httpClientFactory;

        public StockCountController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IDataTableService dataTableService, IHttpClientFactory httpClientFactory)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
            _httpClientFactory = httpClientFactory;
        }

        public IActionResult StockCount()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View("~/Views/Odoo/StockCount.cshtml");
        }

        public IActionResult StockCountDatatable(
            int page = 1,
            int pageSize = 10,
            string sortCol = "stock_count_id",
            string sortDir = "desc",
            int? tag = null,
            string? defaultCode = null,
            string? partName = null,
            string? location = null,
            string? lot = null,
            string? createdBy = null,
            string? dateFrom = null,
            string? dateTo = null)
        {
            var query = _s1context.TrnStockCount.AsNoTracking();

            if (tag.HasValue)
                query = query.Where(r => r.stock_count_tag == tag.Value);
            if (!string.IsNullOrWhiteSpace(defaultCode))
                query = query.Where(r => r.stock_count_default_code != null && r.stock_count_default_code.Contains(defaultCode));
            if (!string.IsNullOrWhiteSpace(partName))
                query = query.Where(r => r.stock_count_part_name != null && r.stock_count_part_name.Contains(partName));
            if (!string.IsNullOrWhiteSpace(location))
                query = query.Where(r => r.stock_count_location != null && r.stock_count_location.Contains(location));
            if (!string.IsNullOrWhiteSpace(lot))
                query = query.Where(r => r.stock_count_lot != null && r.stock_count_lot.Contains(lot));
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
                    r.stock_count_id,
                    r.stock_count_tag,
                    r.stock_count_default_code,
                    r.stock_count_part_name,
                    r.stock_count_location,
                    r.stock_count_lot,
                    r.stock_count_qty,
                    r.stock_count_box_qty,
                    r.stock_count_package_type,
                    r.stock_count_size,
                    r.stock_count_color,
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

        public async Task<IActionResult> GetOdooProduct(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return Json(new { success = false, message = "Code is required." });

            try
            {
                var baseUrl = _config["Odoo:BaseUrl"]!;
                var db      = _config["Odoo:Db"]!;
                var login   = _config["Odoo:Username"]!;
                var password = _config["Odoo:Password"]!;

                var client = _httpClientFactory.CreateClient();

                // Authenticate
                var authBody = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0", method = "call", id = 1,
                    @params = new { db, login, password }
                });
                using var authReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/web/session/authenticate")
                {
                    Content = new StringContent(authBody, Encoding.UTF8, "application/json")
                };
                using var authResp = await client.SendAsync(authReq);
                using var authDoc = JsonDocument.Parse(await authResp.Content.ReadAsStringAsync());
                var authResult = authDoc.RootElement.GetProperty("result");
                if (!authResult.TryGetProperty("uid", out var uid) || uid.ValueKind == JsonValueKind.Null)
                    return Json(new { success = false, message = "Odoo authentication failed." });

                var sessionId = authResult.TryGetProperty("session_id", out var si) ? si.GetString() : null;

                // Search product
                var searchBody = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0", method = "call", id = 1,
                    @params = new
                    {
                        model = "product.template",
                        method = "search_read",
                        args = new object[] {
                            new object[] {
                                new object[] { "default_code", "=", code },
                                new object[] { "scs_type", "=", "main_part" }
                            }
                        },
                        kwargs = new { fields = new[] { "name", "partner_code", "scs_type" }, limit = 0 }
                    }
                });
                using var searchReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/web/dataset/call_kw")
                {
                    Content = new StringContent(searchBody, Encoding.UTF8, "application/json")
                };
                if (sessionId != null)
                    searchReq.Headers.TryAddWithoutValidation("X-Openerp-Session-Id", sessionId);

                using var searchResp = await client.SendAsync(searchReq);
                using var searchDoc = JsonDocument.Parse(await searchResp.Content.ReadAsStringAsync());
                var records = searchDoc.RootElement.GetProperty("result");

                if (!records.EnumerateArray().Any())
                    return Json(new { success = false, message = "No matching product found." });

                var name = records.EnumerateArray().First().GetProperty("name").GetString();
                return Json(new { success = true, part_name = name });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStockCount(TrnStockCountModel req)
        {
            try
            {
                var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employeeId))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                if (req.stock_count_tag.HasValue && await _s1context.TrnStockCount.AnyAsync(r => r.stock_count_tag == req.stock_count_tag.Value))
                    return Json(new { success = false, message = $"Tag {req.stock_count_tag} already exists." });

                var record = new TrnStockCountModel
                {
                    stock_count_tag = req.stock_count_tag,
                    stock_count_default_code = req.stock_count_default_code,
                    stock_count_part_name = req.stock_count_part_name,
                    stock_count_location = req.stock_count_location,
                    stock_count_lot = req.stock_count_lot,
                    stock_count_qty = req.stock_count_qty,
                    stock_count_box_qty = req.stock_count_box_qty,
                    stock_count_package_type = req.stock_count_package_type,
                    stock_count_size = req.stock_count_size,
                    stock_count_color = req.stock_count_color,
                    created_by = await GetEmployeeNameAsync(employeeId),
                    created_date = DateTimeHelper.NowUnspecified
                };

                _s1context.TrnStockCount.Add(record);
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
        public async Task<IActionResult> UpdateStockCount(TrnStockCountModel req)
        {
            try
            {
                var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employeeId))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var record = await _s1context.TrnStockCount.FindAsync(req.stock_count_id);
                if (record == null)
                    return Json(new { success = false, message = "Record not found." });

                if (req.stock_count_tag.HasValue && await _s1context.TrnStockCount.AnyAsync(r => r.stock_count_tag == req.stock_count_tag.Value && r.stock_count_id != req.stock_count_id))
                    return Json(new { success = false, message = $"Tag {req.stock_count_tag} already exists." });

                record.stock_count_tag = req.stock_count_tag;
                record.stock_count_default_code = req.stock_count_default_code;
                record.stock_count_part_name = req.stock_count_part_name;
                record.stock_count_location = req.stock_count_location;
                record.stock_count_lot = req.stock_count_lot;
                record.stock_count_qty = req.stock_count_qty;
                record.stock_count_box_qty = req.stock_count_box_qty;
                record.stock_count_package_type = req.stock_count_package_type;
                record.stock_count_size = req.stock_count_size;
                record.stock_count_color = req.stock_count_color;
                record.modified_by = await GetEmployeeNameAsync(employeeId);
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
