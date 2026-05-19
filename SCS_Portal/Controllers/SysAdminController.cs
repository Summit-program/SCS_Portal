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

        // ── Manage Permissions ──────────────────────────────────
        public IActionResult ManagePermissions()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetPermissionMatrixVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePermission(string permission_code, string permission_name, string menu_module_label, string? permission_description, bool permission_isactive)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.SavePermissionAsync(permission_code, permission_name, menu_module_label, permission_description, permission_isactive, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePermission(string permission_code)
        {
            try
            {
                var (success, message) = await _sysAdminService.DeletePermissionAsync(permission_code);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

[HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePermission([FromBody] TogglePermissionRequest req)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.TogglePermissionAsync(req.role_id, req.permission_code, req.is_allowed, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // ── Manage Menu ─────────────────────────────────────────
        public IActionResult ManageMenu()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetManageMenuVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateModule(string menu_module_label, string menu_module_icon, string? menu_module_notification)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.CreateModuleAsync(menu_module_label, menu_module_icon, menu_module_notification, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateModule(int menu_module_id, string menu_module_label, string menu_module_icon, int menu_module_sort_order, string? menu_module_notification, bool menu_module_isactive)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.UpdateModuleAsync(menu_module_id, menu_module_label, menu_module_icon, menu_module_sort_order, menu_module_notification, menu_module_isactive,empId);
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

        // ── Manage Role ─────────────────────────────────────────
        public IActionResult ManageRole()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetRoles());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRole(int? role_id, string role_name, bool role_isactive)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.SaveRoleAsync(role_id, role_name, role_isactive, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRole(int role_id)
        {
            try
            {
                var (success, message) = await _sysAdminService.DeleteRoleAsync(role_id);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // ── Manage Authorize ────────────────────────────────────
        public IActionResult ManageAuthorize()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetManageAuthorizeVM());
        }

        [HttpGet]
        public IActionResult SearchEmployee(string q)
        {
            if (string.IsNullOrWhiteSpace(q) || q.Length < 2) return Json(new List<object>());
            return Json(_sysAdminService.SearchEmployee(q));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAuthorize(string person_code, int role_id, string? email, string? email_group, bool is_active)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? string.Empty;
                var (success, message) = await _sysAdminService.SaveAuthorizeAsync(person_code, role_id, email, email_group, is_active, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAuthorize(decimal person_id)
        {
            try
            {
                var (success, message) = await _sysAdminService.DeleteAuthorizeAsync(person_id);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // ── Manage Person Permissions ───────────────────────────
        public IActionResult ManagePersonPermissions()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetManagePersonPermVM());
        }

        [HttpGet]
        public IActionResult GetPersonPermissions(string personCode)
        {
            if (string.IsNullOrWhiteSpace(personCode)) return Json(new Dictionary<string, string>());
            return Json(_sysAdminService.GetPersonPermissions(personCode));
        }

        [HttpGet]
        public IActionResult GetPersonEffectivePermCodes(string personCode)
        {
            if (string.IsNullOrWhiteSpace(personCode)) return Json(new string[0]);
            return Json(_sysAdminService.GetPersonEffectivePermCodes(personCode));
        }

        [HttpGet]
        public IActionResult GetPersonMenuBlocks(string personCode)
        {
            if (string.IsNullOrWhiteSpace(personCode)) return Json(new int[0]);
            return Json(_sysAdminService.GetPersonMenuBlocks(personCode));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMenuItemBlock([FromBody] ToggleMenuItemBlockRequest req)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.ToggleMenuItemBlockAsync(req.person_code, req.menu_item_id, req.blocked, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePersonPermission([FromBody] TogglePersonPermRequest req)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.TogglePersonPermAsync(req.person_code, req.permission_code, req.state, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }
    }
}
