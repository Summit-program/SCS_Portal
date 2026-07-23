using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.RPA_CS;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers
{
    public class RPACSController : BaseController
    {
        private readonly IDataTableService _dataTableService;
        private readonly IRpaCSPromptService _promptService;

        public RPACSController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IDataTableService dataTableService, IRpaCSPromptService promptService)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
            _promptService = promptService;
        }

        public IActionResult RpaSO()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        public IActionResult RpaCSPrompt()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        public IActionResult RpaCSPromptDatatable([FromQuery] RpaCSPromptDatatableParams p)
            => Json(_promptService.GetDatatable(p));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRpaCSPrompt(RpaCSPromptRequest req)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _promptService.CreateAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRpaCSPrompt(RpaCSPromptRequest req)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _promptService.UpdateAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRpaCSPrompt(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _promptService.DeleteAsync(id);
            return Json(new { success, message });
        }

        public IActionResult RpaSoDatatable(
            int page = 1,
            int pageSize = 10,
            string sortCol = "rpa_so_id",
            string sortDir = "desc",
            bool? isSuccess = null,
            string? soName = null,
            string? poNumber = null)
        {
            var query = _s1context.TrnRpaSO.AsNoTracking();

if (!string.IsNullOrWhiteSpace(soName))
                query = query.Where(r => r.rpa_so_name != null && r.rpa_so_name.Contains(soName));

            if (!string.IsNullOrWhiteSpace(poNumber))
                query = query.Where(r => r.rpa_so_po_number != null && r.rpa_so_po_number.Contains(poNumber));

            if (isSuccess.HasValue)
                query = query.Where(r => r.rpa_so_is_success == isSuccess.Value);

            var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);

            return Json(new
            {
                success = true,
                data = result.Data.Select(r => new
                {
                    r.rpa_so_id,
                    r.rpa_so_name,
                    r.rpa_so_is_success,
                    r.rpa_so_error_log,
                    r.rpa_so_po_number,
                    r.rpa_so_customer_shortname,
                    r.rpa_so_file_name,
                    r.created_by,
                    created_date = r.created_date.ToString("yyyy-MM-dd HH:mm")
                }),
                result.TotalCount,
                result.TotalPages,
                result.Page,
                result.PageSize
            });
        }
    }
}
