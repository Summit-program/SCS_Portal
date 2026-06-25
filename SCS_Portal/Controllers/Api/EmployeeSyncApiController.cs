using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Services.Odoo.EmployeeSync;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/employee-sync")]
    [ApiController]
    [ServiceFilter(typeof(ApiKeyAuthFilter))]
    public class EmployeeSyncApiController : BaseController
    {
        private readonly IEmployeeSyncService _service;

        public EmployeeSyncApiController(
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            IEmployeeSyncService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        // GET api/employee-sync/preview — active Tiger employees missing from Odoo hr.employee (read-only).
        [HttpGet("preview")]
        public async Task<IActionResult> Preview() => Json(await _service.GetMissingEmployeesAsync());

        // POST api/employee-sync/create-missing — recompute + create the missing employees on Odoo (one-shot).
        [HttpPost("create-missing")]
        public async Task<IActionResult> CreateMissing() => Json(await _service.CreateMissingEmployeesAsync());
    }
}
