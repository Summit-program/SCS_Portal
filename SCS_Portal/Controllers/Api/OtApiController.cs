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

        // ── GET api/ot/week-config?year=2026&month=7 ──────────────────────────
        [HttpGet("week-config")]
        public async Task<IActionResult> GetWeekConfig([FromQuery] int year, [FromQuery] int month)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsHrUserAsync(employeeId) && !await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var weekConfigs = await _service.GetOtWeekConfigsAsync(year, month);
            return Ok(new { weekConfigs });
        }

    }
}
