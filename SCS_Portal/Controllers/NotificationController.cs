using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.Notification.Manage;

namespace SCS_Portal.Controllers
{
    public class NotificationController : BaseController
    {
        private readonly INotificationAdminService _service;

        public NotificationController(
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            INotificationAdminService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        private string EmployeeId => HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? "";

        // ── Notifications ─────────────────────────────────────────────
        public IActionResult ManageNotification()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.Perms = _service.GetPermissionOptions();
            return View(_service.GetAllNotifications());
        }

        // ── Responsibles ──────────────────────────────────────────────
        public IActionResult ManageNotificationResponsible()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.Notifications = _service.GetNotificationOptions();
            return View(_service.GetAllResponsibles());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateNotification(string notification_code, string notification_name, string notification_controller, string notification_action, int notification_order, string? permission_code, bool notification_is_active)
        {
            var result = await _service.CreateNotificationAsync(notification_code, notification_name, notification_controller, notification_action, notification_order, permission_code, notification_is_active, EmployeeId);
            return Json(new { success = result.success, message = result.message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateNotification(int notification_id, string notification_name, string notification_controller, string notification_action, int notification_order, string? permission_code, bool notification_is_active)
        {
            var result = await _service.UpdateNotificationAsync(notification_id, notification_name, notification_controller, notification_action, notification_order, permission_code, notification_is_active, EmployeeId);
            return Json(new { success = result.success, message = result.message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteNotification(int notification_id)
        {
            var result = await _service.DeleteNotificationAsync(notification_id);
            return Json(new { success = result.success, message = result.message });
        }

        [HttpGet]
        public IActionResult SearchEmployee(string q) => Json(_service.SearchEmployee(q));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddResponsible(string notification_code, decimal personID)
        {
            var result = await _service.AddResponsibleAsync(notification_code, personID, EmployeeId);
            return Json(new { success = result.success, message = result.message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveResponsible(int notification_responsible_id)
        {
            var result = await _service.RemoveResponsibleAsync(notification_responsible_id);
            return Json(new { success = result.success, message = result.message });
        }
    }
}
