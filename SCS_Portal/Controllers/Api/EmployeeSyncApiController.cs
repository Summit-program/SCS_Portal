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

        // GET api/employee-sync/preview — both directions: to create + to archive (read-only).
        [HttpGet("preview")]
        public async Task<IActionResult> Preview() => Json(await _service.GetSyncPreviewAsync());

        // POST api/employee-sync/synchronize — recompute + create missing and archive stale on Odoo (one-shot).
        [HttpPost("synchronize")]
        public async Task<IActionResult> Synchronize() => Json(await _service.SynchronizeAsync());
    }
}
