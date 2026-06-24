using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.DummyTracking;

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
        public async Task<IActionResult> GetTabCounts()
        {
            var pending = await _s1context.TrnDummyTracking
                .CountAsync(t => t.dummy_tracking_status == "pending");
            var approved = await _s1context.TrnDummyTracking
                .CountAsync(t => t.dummy_tracking_status == "approved" || t.dummy_tracking_status == "rejected");
            return Json(new { pending, approved });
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
                .Select(m => new { m.map_work_center_id, m.map_work_center_machine, dept = m.map_work_center_dept.ToString(), has_ccd8 = !new[] { "SM12", "SM14", "SM15", "SM17" }.Contains(m.map_work_center_machine) })
                .ToList();
            return Json(data);
        }

        [HttpGet("fi-operators")]
        public IActionResult GetFiOperators()
        {
            var fiDeptIds = _tigercontext.PNM_Dept
                .Where(d => d.deptName.Contains("Final Inspection"))
                .Select(d => d.deptID)
                .ToList();

            var operators = _tigercontext.PNT_Person
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true && fiDeptIds.Contains(p.deptID))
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
    }
}
