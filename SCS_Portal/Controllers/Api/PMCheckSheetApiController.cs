using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.PMCheckSheet;
using System.Globalization;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/pmchecksheet")]
    [ApiController]
    public class PMCheckSheetApiController : BaseController
    {
        private readonly IPMCheckSheetService _service;

        public PMCheckSheetApiController(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IConfiguration config,
            IPMCheckSheetService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        [HttpGet("machines")]
        public IActionResult GetMachinesByDept(string dept)
        {
            if (!Enum.TryParse<scrap_dept>(dept, true, out var deptEnum))
                return Json(new { success = false, message = "Invalid department" });

            // FI's work-center table mixes in non-machine rows (tables etc.) — real FI machines
            // all start with "SM", same filter DummyTracking's work-centers endpoint uses.
            var machines = _s1context.MasMapWorkCenter.AsNoTracking()
                .Where(m => m.map_work_center_dept == deptEnum
                    && (deptEnum != scrap_dept.FI || m.map_work_center_machine.StartsWith("SM")))
                .OrderBy(m => m.map_work_center_machine)
                .Select(m => new { id = m.map_work_center_id, name = m.map_work_center_machine })
                .ToList();

            return Json(new { success = true, data = machines });
        }

        [HttpGet("departments")]
        public async Task<IActionResult> GetDepartments()
        {
            return Json(await _service.GetDepartmentsAsync());
        }

        [HttpGet("check-items")]
        public async Task<IActionResult> GetCheckItems(string dept, int workCenterId)
        {
            var items = await _service.GetCheckItemsAsync(dept, workCenterId);
            return Json(items);
        }

        [HttpGet("results")]
        public async Task<IActionResult> GetCheckResults()
        {
            return Json(await _service.GetCheckResultsAsync());
        }

        [HttpGet("datatable")]
        public async Task<IActionResult> GetDatatable([FromQuery] CheckSheetDatatableParams p)
        {
            return Json(await _service.GetDatatableAsync(p));
        }

        [HttpGet("tab-counts")]
        public async Task<IActionResult> GetTabCounts(string? fromDate, string? toDate, string? dept, int? workCenterId)
        {
            var query = _s1context.TrnCheckSheet.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(fromDate) && DateTime.TryParse(fromDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
                query = query.Where(t => t.check_sheet_datetime >= from);

            if (!string.IsNullOrEmpty(toDate) && DateTime.TryParse(toDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
                query = query.Where(t => t.check_sheet_datetime < to.AddDays(1));

            if (workCenterId.HasValue)
                query = query.Where(t => t.map_work_center_id == workCenterId.Value);

            if (!string.IsNullOrEmpty(dept))
                query = query.Where(t => _s1context.MasMapWorkCenter
                    .Any(m => m.map_work_center_id == t.map_work_center_id && m.map_work_center_dept.ToString() == dept));

            var pending = await query.CountAsync(t => t.check_sheet_status == "pending");
            var approved = await query.CountAsync(t => t.check_sheet_status == "approved" || t.check_sheet_status == "rejected");
            // Unfiltered pending total (same count the NotiLogic computes for the badge) so the
            // sidebar badge can be refreshed client-side after create/approve/reject/delete without a page reload.
            var globalPending = await _s1context.TrnCheckSheet.AsNoTracking()
                .CountAsync(t => t.check_sheet_status == "pending");
            return Json(new { pending, approved, globalPending });
        }

        [HttpGet("detail/{id}")]
        public async Task<IActionResult> GetDetail(int id)
        {
            var data = await _service.GetCheckSheetDetailAsync(id);
            if (data == null) return NotFound();
            return Json(data);
        }
    }
}
