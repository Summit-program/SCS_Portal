using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.PMCheckSheet;

namespace SCS_Portal.Controllers
{
    public class PMCheckSheetController : BaseController
    {
        private readonly IPMCheckSheetService _service;

        public PMCheckSheetController(
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            IConfiguration config,
            IPMCheckSheetService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        public IActionResult CheckSheetEntry(int? id)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.EditId = id;
            return View();
        }

        public IActionResult CheckSheetSummary()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewData["isPMChecker"] = HasPermission("PMCheckSheet.Approve");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(209_715_200)]
        [RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
        public async Task<IActionResult> CreateCheckSheet([FromForm] CreateCheckSheetRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _service.CreateCheckSheetAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(209_715_200)]
        [RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
        public async Task<IActionResult> UpdateCheckSheet([FromForm] UpdateCheckSheetRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _service.UpdateCheckSheetAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveCheckSheet(int id, bool approved)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });
            if (!HasPermission("PMCheckSheet.Approve"))
                return Json(new { success = false, message = "You do not have permission to approve check sheets." });

            var (success, message) = await _service.ApproveCheckSheetAsync(id, approved, employeeId);
            return Json(new { success, message });
        }

        [HttpGet]
        public async Task<IActionResult> ExportCheckSheet(string? fromDate, string? toDate, string? dept, int? workCenterId)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            var p = new CheckSheetDatatableParams
            {
                FromDate = fromDate,
                ToDate = toDate,
                Dept = dept,
                WorkCenterId = workCenterId,
                Page = 1,
                PageSize = int.MaxValue
            };
            var (bytes, fileName) = await _service.ExportExcelAsync(p);
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        public async Task<IActionResult> ManageCheckItem()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(await _service.GetManageCheckItemsAsync());
        }

        public async Task<IActionResult> ManageCheckResult()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(await _service.GetManageCheckResultsAsync());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(209_715_200)]
        [RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
        public async Task<IActionResult> CreateCheckItem([FromForm] CreateCheckItemRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check items." });

            var (success, message) = await _service.CreateCheckItemAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(209_715_200)]
        [RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
        public async Task<IActionResult> UpdateCheckItem([FromForm] UpdateCheckItemRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check items." });

            var (success, message) = await _service.UpdateCheckItemAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCheckItem(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check items." });

            var (success, message) = await _service.DeleteCheckItemAsync(id, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CopyCheckItems(string dept, int? sourceWorkCenterId, int targetWorkCenterId)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check items." });

            var (success, message) = await _service.CopyCheckItemsAsync(dept, sourceWorkCenterId, targetWorkCenterId, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCheckResult([FromForm] CreateCheckResultRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check results." });

            var (success, message) = await _service.CreateCheckResultAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCheckResult([FromForm] UpdateCheckResultRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check results." });

            var (success, message) = await _service.UpdateCheckResultAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCheckResult(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("PMCheckSheet.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage check results." });

            var (success, message) = await _service.DeleteCheckResultAsync(id, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCheckSheet(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _service.DeleteCheckSheetAsync(id);
            return Json(new { success, message });
        }
    }
}
