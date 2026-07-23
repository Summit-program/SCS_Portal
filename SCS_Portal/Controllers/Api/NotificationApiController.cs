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

        // POST api/notification/dispatch-personal — emails each employee a digest of their OWN
        // pending items (personal notifications = those on a Personal-module menu item). Recipient
        // is the item owner, so this is separate from /dispatch (which mails responsible people).
        [HttpPost("dispatch-personal")]
        public IActionResult DispatchPersonal()
        {
            var (recipients, sent, failed) = DispatchPersonalEmails();
            return Json(new { success = true, recipients, sent, failed });
        }

        // GET api/notification/dispatch-personal/preview — the full recipient list the personal
        // dispatch WOULD email (everyone with >=1 pending personal item), as JSON. Sends nothing.
        [HttpGet("dispatch-personal/preview")]
        public IActionResult DispatchPersonalPreview()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var emails = NotificationService.BuildPersonalEmails(baseUrl);
            var recipients = emails.Select(e => new
            {
                e.Name,
                e.Email,
                total = e.Items.Sum(i => i.count),
                items = e.Items.Select(i => new { i.name, i.count })
            });
            return Json(new { success = true, count = emails.Count, recipients });
        }
    }
}
