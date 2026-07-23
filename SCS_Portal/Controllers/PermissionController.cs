using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Shared;
using SCS_Portal.Services.SysAdmin;

namespace SCS_Portal.Controllers
{
    // Permission administration: roles, role/permission matrix, authorization,
    // and person/department overrides. Backed by ISysAdminService.
    public class PermissionController : BaseController
    {
        private readonly ISysAdminService _sysAdminService;

        public PermissionController(IConfiguration config, ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, ISysAdminService sysAdminService)
            : base(config, tigercontext, s1context)
        {
            _sysAdminService = sysAdminService;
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

        // ── Manage Department Permissions ───────────────────────
        public IActionResult ManageDeptPermissions()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(_sysAdminService.GetManageDeptPermVM());
        }

        [HttpGet]
        public IActionResult GetDeptPermissions(string deptId)
        {
            if (string.IsNullOrWhiteSpace(deptId)) return Json(new Dictionary<string, string>());
            return Json(_sysAdminService.GetDeptPermissions(deptId));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleDeptPermission([FromBody] ToggleDeptPermRequest req)
        {
            try
            {
                var empId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
                var (success, message) = await _sysAdminService.ToggleDeptPermAsync(req.dept_id, req.permission_code, req.state, empId);
                return Json(new { success, message });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }
    }
}
