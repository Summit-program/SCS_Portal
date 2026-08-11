using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.DummyTracking;

namespace SCS_Portal.Controllers
{
    public class DummyTrackingController : BaseController
    {
        private readonly IDummyTrackingService _service;

        public DummyTrackingController(
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            IConfiguration config,
            IDummyTrackingService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        public IActionResult DummySummary()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.WorkCenters = GetWorkCenterItems();
            ViewData["isDummyChecker"] = HasPermission("Dummy.Approve");
            return View();
        }

        public IActionResult DummyRecord(int? id)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.EditId = id;
            ViewBag.WorkCenters = GetWorkCenterItems();
            ViewBag.Operators = _tigercontext.PNT_Person
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true && p.deptID == 8)
                .OrderBy(p => p.FnameE)
                .Select(p => new SelectListItem((p.FnameE + " " + p.LnameE).Trim(), p.PersonCode))
                .ToList();
            return View();
        }

        public async Task<IActionResult> ManageCamera()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(await _service.GetManageCamerasAsync());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCamera(string name, int? sort_order)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.CreateCameraAsync(name, sort_order, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCamera(int camera_id, string name, int? sort_order, bool isactive)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.UpdateCameraAsync(camera_id, name, sort_order, isactive, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCamera(int camera_id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.DeleteCameraAsync(camera_id, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCamReason(int camera_id, string desc)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.CreateCamReasonAsync(camera_id, desc, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCamReason(int reason_cam_id, string desc, bool isactive)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.UpdateCamReasonAsync(reason_cam_id, desc, isactive, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCamReason(int reason_cam_id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.DeleteCamReasonAsync(reason_cam_id, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMachineCamera(int work_center_id, int camera_id, bool has)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!HasPermission("Dummy.Manage"))
                return Json(new { success = false, message = "You do not have permission to manage cameras." });

            var (success, message) = await _service.ToggleMachineCameraAsync(work_center_id, camera_id, has, employeeId);
            return Json(new { success, message });
        }

        private List<SelectListItem> GetWorkCenterItems() =>
            _s1context.MasMapWorkCenter
                .AsNoTracking()
                .Where(m => m.map_work_center_dept == scrap_dept.FI && m.map_work_center_machine.StartsWith("SM"))
                .OrderBy(m => m.map_work_center_machine)
                .Select(m => new SelectListItem(m.map_work_center_machine, m.map_work_center_id.ToString()))
                .ToList();

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(209_715_200)]                                  // 200 MB — allow several large phone photos
        [RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
        public async Task<IActionResult> CreateDummyTracking([FromForm] CreateDummyTrackingRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });
            var (success, message) = await _service.CreateAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(209_715_200)]                                  // 200 MB — allow several large phone photos
        [RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
        public async Task<IActionResult> UpdateDummyTracking([FromForm] UpdateDummyTrackingRequest request)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });
            var (success, message) = await _service.UpdateAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveDummyTracking(int id, bool approved, bool result)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });
            if (!HasPermission("Dummy.Approve"))
                return Json(new { success = false, message = "You do not have permission to approve dummy records." });
            var (success, message) = await _service.ApproveAsync(id, approved, result, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDummyTracking(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });
            var (success, message) = await _service.DeleteAsync(id);
            return Json(new { success, message });
        }

        [HttpGet]
        public async Task<IActionResult> ExportDummyTracking(string? fromDate, string? toDate, int? workCenterId, string? tab, bool? result)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            var p = new DummyTrackingDatatableParams
            {
                FromDate = fromDate,
                ToDate = toDate,
                WorkCenterId = workCenterId,
                Tab = tab,
                Result = result,
                Page = 1,
                PageSize = int.MaxValue
            };
            var (bytes, fileName) = await _service.ExportExcelAsync(p);
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
    }
}
