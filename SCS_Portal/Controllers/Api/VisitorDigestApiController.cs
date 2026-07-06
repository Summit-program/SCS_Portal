using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Services.VisitorRequest.Digest;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/visitor-digest")]
    [ApiController]
    [ServiceFilter(typeof(ApiKeyAuthFilter))]
    public class VisitorDigestApiController : BaseController
    {
        private readonly IDigestService _digest;

        public VisitorDigestApiController(
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            IDigestService digest)
            : base(config, tigercontext, s1context)
        {
            _digest = digest;
        }

        // POST api/visitor-digest/visitor-notify — send today's visitor digest to LINE (called by the daily scheduler bat).
        [HttpPost("visitor-notify")]
        public async Task<IActionResult> VisitorNotify() => Json(await _digest.RunAsync(DateTime.Now, preview: false));
    }
}
