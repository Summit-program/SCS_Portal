using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.DummyTracking;
using System.Globalization;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/dummy")]
    [ApiController]
    public class DummyTrackingApiController : BaseController
    {
        private readonly IDummyTrackingService _service;

        public DummyTrackingApiController(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IConfiguration config,
            IDummyTrackingService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        [HttpGet("datatable")]
        public async Task<IActionResult> GetDatatable([FromQuery] DummyTrackingDatatableParams p)
        {
            return Json(await _service.GetDatatableAsync(p));
        }

        [HttpGet("tab-counts")]
        public async Task<IActionResult> GetTabCounts(string? fromDate, string? toDate, int? workCenterId)
        {
            var query = _s1context.TrnDummyTracking.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(fromDate) && DateTime.TryParse(fromDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
                query = query.Where(t => t.dummy_tracking_date >= from);

            if (!string.IsNullOrEmpty(toDate) && DateTime.TryParse(toDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
                query = query.Where(t => t.dummy_tracking_date < to.AddDays(1));

            if (workCenterId.HasValue)
                query = query.Where(t => t.map_work_center_id == workCenterId.Value);

            var pending = await query
                .CountAsync(t => t.dummy_tracking_status == "pending");
            var approved = await query
                .CountAsync(t => t.dummy_tracking_status == "approved" || t.dummy_tracking_status == "rejected");
            // Global (unfiltered) pending count — mirrors NotificationService.DummyPendingNoti so the
            // sidebar badge can be refreshed client-side after approve/reject/delete without a page reload.
            var globalPending = await _s1context.TrnDummyTracking.AsNoTracking()
                .CountAsync(t => t.dummy_tracking_status == "pending");
            return Json(new { pending, approved, globalPending });
        }

        [HttpGet("record/{id}")]
        public async Task<IActionResult> GetRecord(int id)
        {
            var data = await _service.GetByIdAsync(id);
            if (data == null) return NotFound();
            return Json(data);
        }

        [HttpGet("work-centers")]
        public IActionResult GetWorkCenters()
        {
            var data = _s1context.MasMapWorkCenter
                .AsNoTracking() 
                .Where(m => m.map_work_center_dept == scrap_dept.FI && m.map_work_center_machine.StartsWith("SM"))
                .OrderBy(m => m.map_work_center_machine)
                .Select(m => new { m.map_work_center_id, m.map_work_center_machine, dept = m.map_work_center_dept.ToString() })
                .ToList();
            return Json(data);
        }

        [HttpGet("fi-operators")]
        public IActionResult GetFiOperators()
        {
            var operators = _tigercontext.PNT_Person
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true && p.deptID == 8)
                .OrderBy(p => p.FnameE)
                .Select(p => new
                {
                    id = p.PersonCode,
                    name = (p.FnameE + " " + p.LnameE).Trim()
                })
                .ToList();

            return Json(operators);
        }

        [HttpGet("reason-cams")]
        public IActionResult GetReasonCams()
        {
            var data = _s1context.MasMapReasonCam
                .AsNoTracking()
                .Where(r => r.reason_cam_isactive)
                .OrderBy(r => r.reason_cam_sort_order)
                .ThenBy(r => r.reason_cam_name)
                .Select(r => new
                {
                    r.reason_cam_id,
                    r.reason_cam_name,
                    r.reason_cam_desc
                })
                .ToList();
            return Json(data);
        }

        [HttpGet("cameras")]
        public async Task<IActionResult> GetCameras()
        {
            return Json(await _service.GetCamerasAsync());
        }
    }
}
