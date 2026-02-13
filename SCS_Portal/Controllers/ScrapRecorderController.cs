using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.ServiceInterfaces;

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

            ViewBag.ScrapRecorder = "active";
            ViewBag.scrapDataEntry = "active";

            return View();
        }

        public IActionResult ScrapChecker()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.ScrapRecorder = "active";
            ViewBag.scrapChecker = "active";

            return View();
        }

        [HttpGet]
        public IActionResult GetMachinesByDept(string dept)
        {
            try
            {
                var machines = _s1context.MasMapWorkCenter
                    .Where(m => m.map_work_center_dept == dept)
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
                var reasons = _s1context.MasScrapReason
                    .Where(r => r.scrap_reason_dept == dept && r.scrap_reason_category == category)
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
            try
            {
                var scrap = _s1context.TrnScrap
                    .Where(s => s.scrap_id == id)
                    .Select(s => new
                    {
                        s.scrap_id,
                        s.scrap_date,
                        s.scrap_category,
                        s.map_work_center_id,
                        s.scrap_part,
                        s.scrap_lot,
                        s.scrap_woc,
                        s.scrap_total_weight,
                        s.scrap_tare_weight,
                        s.scrap_tray_weight,
                        s.scrap_weight,
                        s.scrap_ng_weight,
                        s.scrap_ng_quantity,
                        s.scrap_reason,
                        s.scrap_container_id,
                        s.scrap_remark,
                        s.scrap_image_entry,
                        s.scrap_status,
                        s.scrap_emp_id,
                        dept = _s1context.MasMapWorkCenter
                            .Where(m => m.map_work_center_id == s.map_work_center_id)
                            .Select(m => m.map_work_center_dept)
                            .FirstOrDefault(),
                        machine = _s1context.MasMapWorkCenter
                            .Where(m => m.map_work_center_id == s.map_work_center_id)
                            .Select(m => m.map_work_center_machine)
                            .FirstOrDefault()
                    })
                    .FirstOrDefault();

                if (scrap == null)
                    return Json(new { success = false, message = "Record not found." });

                // Look up recorder name from separate DB context
                var recorderName = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode == scrap.scrap_emp_id)
                    .Select(p => (p.FnameE + " " + p.LnameE).Trim())
                    .FirstOrDefault() ?? scrap.scrap_emp_id;

                return Json(new { success = true, data = new { scrap.scrap_id, scrap.scrap_date, scrap_category = scrap.scrap_category.ToString(), scrap.map_work_center_id, scrap.scrap_part, scrap.scrap_lot, scrap.scrap_woc, scrap.scrap_total_weight, scrap.scrap_tare_weight, scrap.scrap_tray_weight, scrap.scrap_weight, scrap.scrap_ng_weight, scrap.scrap_ng_quantity, scrap.scrap_reason, scrap.scrap_container_id, scrap.scrap_remark, scrap.scrap_image_entry, scrap.scrap_status, scrap.scrap_emp_id, scrap.dept, scrap.machine, recorder_name = recorderName } });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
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
        public async Task<IActionResult> UpdatePrintStatus(int scrapId)
        {
            try
            {
                var result = await _scrapService.UpdateScrapPrintStatusAsync(scrapId);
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
