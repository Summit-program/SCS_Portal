using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Shared;
using SCS_Portal.Services.SysAdmin;

namespace SCS_Portal.Controllers
{
    public class SysAdminController : BaseController
    {
        private readonly ISysAdminService _sysAdminService;

        public SysAdminController(IConfiguration config, ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, ISysAdminService sysAdminService)
            : base(config, tigercontext, s1context)
        {
            _sysAdminService = sysAdminService;
        }

        // ── Manage Menu ─────────────────────────────────────────
        public IActionResult ManageMenu()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetManageMenuVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateModule(string menu_module_label, string menu_module_icon, string? menu_module_notification, int? menu_parent_module_id)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.CreateModuleAsync(menu_module_label, menu_module_icon, menu_module_notification, menu_parent_module_id, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateModule(int menu_module_id, string menu_module_label, string menu_module_icon, int menu_module_sort_order, string? menu_module_notification, bool menu_module_isactive, int? menu_parent_module_id)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.UpdateModuleAsync(menu_module_id, menu_module_label, menu_module_icon, menu_module_sort_order, menu_module_notification, menu_module_isactive, menu_parent_module_id, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteModule(int menu_module_id)
        {
            try
            {
                var (success, message) = await _sysAdminService.DeleteModuleAsync(menu_module_id);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveModuleOrder([FromBody] List<ModuleOrderItem> items)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? string.Empty;
                var (success, message) = await _sysAdminService.SaveModuleOrderAsync(items, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateItem(int menu_module_id, string menu_item_label, string menu_item_controller, string menu_item_view, string? menu_item_permission_code, string? menu_item_notification, int menu_item_sort_order, string? menu_item_icon)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.CreateItemAsync(menu_module_id, menu_item_label, menu_item_controller, menu_item_view, menu_item_permission_code, menu_item_notification, menu_item_sort_order, menu_item_icon, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateItem(int menu_item_id, int menu_module_id, string menu_item_label, string menu_item_controller, string menu_item_view, string? menu_item_permission_code, string? menu_item_notification, int menu_item_sort_order, string? menu_item_icon)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.UpdateItemAsync(menu_item_id, menu_module_id, menu_item_label, menu_item_controller, menu_item_view, menu_item_permission_code, menu_item_notification, menu_item_sort_order, menu_item_icon, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteItem(int menu_item_id)
        {
            try
            {
                var (success, message) = await _sysAdminService.DeleteItemAsync(menu_item_id);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveItemOrder([FromBody] List<ItemOrderItem> items)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? string.Empty;
                var (success, message) = await _sysAdminService.SaveItemOrderAsync(items, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // ── Login Log ───────────────────────────────────────────
        public IActionResult LoginLog()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }
    }
}
