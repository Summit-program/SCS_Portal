using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/ot")]
    [ApiController]
    public class OtApiController : BaseController
    {
        private readonly IBudgetControlService   _service;

        public OtApiController(
            IBudgetControlService service,
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        // ── GET api/ot/table?year=2026&month=7&week=1 ─────────────────────────
        [HttpGet("table")]
        public async Task<IActionResult> GetTable([FromQuery] OtTableParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsHrUserAsync(employeeId) && !await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var result = await _service.GetOtTableAsync(p);
            return Ok(result);
        }

        // ── POST api/ot/save-plan ─────────────────────────────────────────────
        [HttpPost("save-plan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePlan([FromBody] OtSavePlanRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsHrUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _service.SaveOtPlanAsync(
                req.Year, req.Month, req.DeptCode, req.Rows, employeeId);

            return Ok(new { success, message });
        }

        // ── POST api/ot/save-week-actual ──────────────────────────────────────
        [HttpPost("save-week-actual")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveWeekActual([FromBody] List<OtActualSaveRow> rows)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsHrUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _service.SaveOtWeekActualAsync(rows, employeeId);
            return Ok(new { success, message });
        }

        // ── POST api/ot/save-month-actual ─────────────────────────────────────
        [HttpPost("save-month-actual")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMonthActual([FromBody] OtMonthActualSaveRow row)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsHrUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _service.SaveOtMonthActualAsync(row, employeeId);
            return Ok(new { success, message });
        }

        // ── POST api/ot/revise ────────────────────────────────────────────────
        [HttpPost("revise")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Revise([FromBody] OtReviseRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsHrUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _service.ReviseOtPlanAsync(req, employeeId);
            return Ok(new { success, message });
        }

        // ── GET api/ot/plan-revisions ─────────────────────────────────────────
        [HttpGet("plan-revisions")]
        public async Task<IActionResult> GetPlanRevisions([FromQuery] int year, [FromQuery] int month)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsHrUserAsync(employeeId) && !await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var revisions = await _service.GetPlanRevisionsAsync(year, month);
            return Ok(new { revisions });
        }

        // ── POST api/ot/save-plan-revision ────────────────────────────────────
        [HttpPost("save-plan-revision")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePlanRevision([FromBody] OtPlanRevisionSaveRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsHrUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _service.SavePlanRevisionAsync(req, employeeId);
            return Ok(new { success, message });
        }

        // ── POST api/ot/freeze ────────────────────────────────────────────────
        [HttpPost("freeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Freeze([FromBody] OtFreezeRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _service.FreezeOtAsync(req, employeeId);
            return Ok(new { success, message });
        }

        // ── POST api/ot/unfreeze ──────────────────────────────────────────────
        [HttpPost("unfreeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnFreeze([FromBody] OtFreezeRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired." });

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Ok(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _service.UnFreezeOtAsync(req, employeeId);
            return Ok(new { success, message });
        }
    }

    // ── Request body models ───────────────────────────────────────────────────
    public class OtSavePlanRequest
    {
        public int    Year    { get; set; }
        public int    Month   { get; set; }
        public string DeptCode { get; set; } = string.Empty;
        public List<OtPlanSaveRow> Rows { get; set; } = new();
    }

    public class OtGroupMappingRequest
    {
        public int?   Id           { get; set; }
        public string DeptCmb2Code { get; set; } = string.Empty;
        public string ShortName    { get; set; } = string.Empty;
        public string GroupName    { get; set; } = string.Empty;
        public int    SortOrder    { get; set; }
        public bool   IsActive     { get; set; }
    }

    public class OtGroupMappingDeleteRequest
    {
        public int Id { get; set; }
    }

    public class OtGroupMappingToggleRequest
    {
        public int  Id       { get; set; }
        public bool IsActive { get; set; }
    }
}
