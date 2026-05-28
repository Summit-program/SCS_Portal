using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Odoo;
using SCS_Portal.Services.StockCount.StockCountWip;

namespace SCS_Portal.Controllers
{
    public class StockCountWipController : BaseController
    {
        private readonly IStockCountWipService _service;

        public StockCountWipController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IStockCountWipService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        public IActionResult StockCountWip()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.DeptList = _service.GetDeptList();
            return View("~/Views/Odoo/StockCountWip.cshtml");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStockCountWip(TrnStockCountWipModel req)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _service.CreateStockCountWipAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStockCountWip(TrnStockCountWipModel req)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _service.UpdateStockCountWipAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteStockCountWip(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _service.DeleteStockCountWipAsync(id);
            return Json(new { success, message });
        }
    }
}
