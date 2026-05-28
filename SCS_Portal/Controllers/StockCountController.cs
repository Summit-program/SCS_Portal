using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Odoo;
using SCS_Portal.Services.StockCount.StockCountFG;

namespace SCS_Portal.Controllers
{
    public class StockCountController : BaseController
    {
        private readonly IStockCountFGService _service;

        public StockCountController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IStockCountFGService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        public IActionResult StockCount()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.DeptList = _service.GetDeptList();
            return View("~/Views/Odoo/StockCount.cshtml");
        }

        public IActionResult StockCountImport()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View("~/Views/Odoo/StockCountImport.cshtml");
        }

        [HttpPost]
        public async Task<IActionResult> PreviewImport(IFormFile file)
        {
            var (success, rows, message) = await _service.PreviewImportAsync(file);
            if (!success) return Json(new { success = false, message });
            return Json(new { success = true, rows });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmImport(string rows)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, imported, skipped, message) = await _service.ConfirmImportAsync(rows, employeeId);
            if (success) return Json(new { success = true, imported, skipped });
            return Json(new { success = false, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStockCount(TrnStockCountModel req)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _service.CreateStockCountAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStockCount(TrnStockCountModel req)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _service.UpdateStockCountAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteStockCount(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _service.DeleteStockCountAsync(id);
            return Json(new { success, message });
        }
    }
}
