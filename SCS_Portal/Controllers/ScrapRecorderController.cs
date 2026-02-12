using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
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
        public IActionResult GetReasonsByDept(string dept)
        {
            try
            {
                var reasons = _s1context.MasScrapReason
                    .Where(r => r.scrap_reason_dept == dept)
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

                return Json(new { success = true, data = scrap });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        //[HttpPost]
        //public async Task<IActionResult> UpdateScrap(UpdateScrapRequest request)
        //{
        //    try
        //    {
        //        var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
        //        if (string.IsNullOrEmpty(employee_id))
        //            return Json(new { success = false, message = "Session expired. Please login again." });

        //        var result = await _scrapService.UpdateScrapAsync(request, employee_id);
        //        return Json(new { success = result.success, message = result.message });
        //    }
        //    catch (Exception ex)
        //    {
        //        var innerMessage = ex.InnerException?.Message ?? ex.Message;
        //        return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
        //    }
        //}

        //[HttpPost]
        //public IActionResult UpdateScrapStatus(int scrap_id, string status, string remark = "")
        //{
        //    try
        //    {
        //        var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
        //        if (string.IsNullOrEmpty(employee_id))
        //            return Json(new { success = false, message = "Session expired." });

        //        var scrap = _s1context.TrnScrapRecorder.FirstOrDefault(s => s.scrap_id == scrap_id);
        //        if (scrap == null)
        //            return Json(new { success = false, message = "Record not found." });

        //        scrap.scrap_status = status;
        //        scrap.checker_id = employee_id;
        //        scrap.scrap_remark = remark;
        //        scrap.checked_date = DateTime.Now;

        //        _s1context.SaveChanges();
        //        return Json(new { success = true });
        //    }
        //    catch (Exception ex)
        //    {
        //        return Json(new { success = false, message = ex.Message });
        //    }
        //}
    }
}
