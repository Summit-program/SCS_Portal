using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Filters;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/notification")]
    [ApiController]
    [ServiceFilter(typeof(ApiKeyAuthFilter))]
    public class NotificationApiController : BaseController
    {
        public NotificationApiController(
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context)
            : base(config, tigercontext, s1context)
        {
        }

        // POST api/notification/dispatch  — loops notifications with pending items and emails
        // each notification's responsible people (one mail per notification, multiple recipients).
        [HttpPost("dispatch")]
        public IActionResult Dispatch()
        {
            var (recipients, sent, failed) = DispatchResponsibleEmails();
            return Json(new { success = true, recipients, sent, failed });
        }
    }
}
