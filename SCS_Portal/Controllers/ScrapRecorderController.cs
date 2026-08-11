using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.ScrapRecorder;

namespace SCS_Portal.Controllers
{
    public class ScrapRecorderController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IConfiguration _config;
        private readonly IScrapRecorderService _scrapService;

        public ScrapRecorderController(ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, IConfiguration config, IScrapRecorderService scrapService) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _s1context = s1context;
            _config = config;
            _scrapService = scrapService;
        }

        public IActionResult ScrapDataEntry()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            return View();
        }

        public IActionResult ScrapChecker()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            return View();
        }

        public IActionResult MyScrap()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            return View();
        }
        public IActionResult ManageMachineDept()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var machines = _s1context.MasMapWorkCenter.OrderBy(m => m.map_work_center_dept).ThenBy(m => m.map_work_center_machine).ToList();
            return View(machines);
        }

        // Opens (inline) a freshly generated PDF of machine QR codes — for printing and
        // sticking on the physical machines. dept/machine mirror the page filters.
        [HttpGet]
        public async Task<IActionResult> MachineQrPdf(string? dept = null, string? machine = null)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            var (bytes, fileName) = await _scrapService.GetMachineQrPdfAsync(dept, machine);
            Response.Headers.ContentDisposition = $"inline; filename={fileName}";
            return File(bytes, "application/pdf");
        }

        public IActionResult ManageScrapReason()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var reasons = _s1context.MasScrapReason.OrderBy(r => r.scrap_reason_dept).ThenBy(r => r.scrap_reason_category).ThenBy(r => r.scrap_reason_name).ToList();
            return View(reasons);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateMachine(string map_work_center_machine, string map_work_center_dept)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.CreateMachineAsync(map_work_center_machine, map_work_center_dept, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateMachine(int map_work_center_id, string map_work_center_machine, string map_work_center_dept)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.UpdateMachineAsync(map_work_center_id, map_work_center_machine, map_work_center_dept, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMachine(int map_work_center_id)
        {
            try
            {
                var result = await _scrapService.DeleteMachineAsync(map_work_center_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteScrap(int scrap_id)
        {
            try
            {
                var result = await _scrapService.DeleteScrapAsync(scrap_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateScrapReason(string scrap_reason_name, string scrap_reason_dept, string scrap_reason_category)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.CreateScrapReasonAsync(scrap_reason_name, scrap_reason_dept, scrap_reason_category, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateScrapReason(int scrap_reason_id, string scrap_reason_name, string scrap_reason_dept, string scrap_reason_category)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.UpdateScrapReasonAsync(scrap_reason_id, scrap_reason_name, scrap_reason_dept, scrap_reason_category, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteScrapReason(int scrap_reason_id)
        {
            try
            {
                var result = await _scrapService.DeleteScrapReasonAsync(scrap_reason_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpGet]
        public IActionResult GetMachinesByDept(string dept)
        {
            try
            {
                var deptEnum = Enum.Parse<scrap_dept>(dept);
                var machines = _s1context.MasMapWorkCenter
                    .Where(m => m.map_work_center_dept == deptEnum)
                    .Select(m => new
                    {
                        id = m.map_work_center_id,
                        name = m.map_work_center_machine
                    })
                    .ToList();

                return Json(new { success = true, data = machines });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateScrap(CreateScrapRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.CreateScrapAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpGet]
        public IActionResult GetReasonsByDeptAndCategory(string dept, string category)
        {
            try
            {
                var deptEnum = Enum.Parse<scrap_dept>(dept);
                var categoryEnum = Enum.Parse<scrap_category>(category);
                var reasons = _s1context.MasScrapReason
                    .Where(r => r.scrap_reason_dept == deptEnum && r.scrap_reason_category == categoryEnum)
                    .Select(r => new
                    {
                        id = r.scrap_reason_id,
                        name = r.scrap_reason_name
                    })
                    .ToList();

                return Json(new { success = true, data = reasons });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public IActionResult GetScrapById(int id)
        {
            var scrap = _scrapService.GetScrapById(id);
            if (scrap == null)
                return Json(new { success = false, message = "Record not found." });

            return Json(new { success = true, data = scrap });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateScrap(UpdateScrapRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.UpdateScrapAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckScrap(int scrap_id, IFormFile? checker_photo)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.CheckScrapAsync(scrap_id, checker_photo, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetScrapForPrint(int scrapId)
        {
            try
            {
                var result = await _scrapService.GetScrapForPrintAsync(scrapId);
                if (!result.success)
                    return Json(new { success = false, message = result.message });
                return Json(new { success = true, data = result.data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePrintStatus(int scrapId)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                    return Json(new { success = false, message = "Session expired. Please login again." });

                var result = await _scrapService.UpdateScrapPrintStatusAsync(scrapId, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> PrintScrap(int scrapId)
        {
            try
            {
                var result = await _scrapService.GetScrapForPrintAsync(scrapId);
                if (!result.success || result.data == null)
                    return Content($"<script>alert('{result.message}'); window.close();</script>", "text/html");
                return View(result.data);
            }
            catch (Exception ex)
            {
                return Content($"<script>alert('เกิดข้อผิดพลาด: {ex.Message}'); window.close();</script>", "text/html");
            }
        }
    }
}
