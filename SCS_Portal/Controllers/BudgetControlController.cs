using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.Shared;
using SCS_Portal.Services.BudgetControl;

namespace SCS_Portal.Controllers
{
    public class BudgetControlController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IBudgetControlService _budgetControlService;

        public BudgetControlController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IBudgetControlService budgetControlService) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
            _budgetControlService = budgetControlService;
        }

        // Keeps MasPersonPermission in sync with the current employee's dept every time
        // they hit a Budget Control page, so the generic permission-based sidebar/menu
        // filtering in BaseController (unmodified, runs on every page) shows/hides these
        // items correctly everywhere afterwards — not only while inside this module.
        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (!string.IsNullOrWhiteSpace(employeeId))
                await _budgetControlService.SyncPersonBudgetPermissionsAsync(employeeId);

            await base.OnActionExecutionAsync(context, next);
        }

        // Visibility is governed by menu_item_permission_code (synced above); this only
        // reorders the already-permission-filtered items into the desired display order.
        protected override void CustomizeSidebar(List<SidebarModuleVM> modules)
        {
            var budgetModule = modules.FirstOrDefault(m => m.Label?.Trim() == "Budget Control");
            if (budgetModule == null) return;

            var desiredOrder = new[] { "Summary", "Expenses", "AccountCodeManage", "OTPlan", "OTDashboard" };
            budgetModule.Items = desiredOrder
                .Select(action => budgetModule.Items.FirstOrDefault(i => i.Action == action))
                .Where(i => i != null)
                .Select(i => i!)
                .ToList();
        }

        public IActionResult Summary()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var deptCode = ViewData["deptCode"] as string;
            var dept = ViewData["dept"] as string;
            if ((string.IsNullOrEmpty(deptCode) || !deptCode.StartsWith("02AF")) && dept != "บัญชีและการเงิน")
            {
                return RedirectToAction("Index", "Home");
            }
            return View();
        }

        public async Task<IActionResult> Expenses()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var mappedDeptCodes = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(x => x.map_gl_dept_isactive)
                .Select(x => x.dept_cmb2code)
                .Distinct()
                .ToListAsync();

            var deptList = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(x => mappedDeptCodes.Contains(x.deptCode))
                .OrderBy(x => x.deptCode)
                .ToListAsync();

            ViewData["deptList"] = deptList;
            return View();
        }

        // Annual expense plan grid — data (dept scoping) resolved server-side by the API.
        public IActionResult ExpensesPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        public IActionResult AccountCodeManage()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var deptCode = ViewData["deptCode"] as string;
            var dept = ViewData["dept"] as string;
            if ((string.IsNullOrEmpty(deptCode) || !deptCode.StartsWith("02AF")) && dept != "บัญชีและการเงิน")
            {
                return RedirectToAction("Index", "Home");
            }
            return View("GLManagent");
        }

        public async Task<IActionResult> OTPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var deptCode = ViewData["deptCode"] as string;
            var dept     = ViewData["dept"]     as string;
            var isHr         = !string.IsNullOrEmpty(deptCode) && deptCode.StartsWith("03HR");
            var isAccounting = (!string.IsNullOrEmpty(deptCode) && deptCode.StartsWith("02AF"))
                             || dept == "บัญชีและการเงิน";

            if (!isHr && !isAccounting)
            {
                return RedirectToAction("Index", "Home");
            }

            var deptList = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .OrderBy(x => x.deptName)
                .ToListAsync();

            ViewData["isHr"]         = isHr;
            ViewData["isAccounting"] = isAccounting;
            ViewData["deptList"]     = deptList;
            return View();
        }

        public IActionResult OTDashboard()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var deptCode = ViewData["deptCode"] as string;
            var dept     = ViewData["dept"]     as string;
            var isHr          = !string.IsNullOrEmpty(deptCode) && deptCode.StartsWith("03HR");
            var isAccounting  = (!string.IsNullOrEmpty(deptCode) && deptCode.StartsWith("02AF"))
                             || dept == "บัญชีและการเงิน";

            if (!isHr && !isAccounting)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewData["isHr"]         = isHr;
            ViewData["isAccounting"] = isAccounting;
            return View();
        }

        // ── Expenses CRUD (moved from BudgetControlApiController per README: CRUD stays in the MVC controller) ──

        // POST /BudgetControl/SaveRemark
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRemark([FromBody] SaveRemarkRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _budgetControlService.SaveRemarkAsync(req.ExpenseId, req.Remark, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveRevisions
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRevisions([FromBody] SaveRevisionsRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _budgetControlService.SaveRevisionsAsync(req.Revisions, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/FreezeExpenseMonth
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FreezeExpenseMonth([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _budgetControlService.FreezeMonthAsync(req.Year, req.Month, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UnfreezeExpenseMonth
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnfreezeExpenseMonth([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _budgetControlService.UnfreezeMonthAsync(req.Year, req.Month, employeeId);
            return Json(new { success, message });
        }

        // ── Manage Account Codes CRUD (moved from BudgetControlApiController) ──

        // POST /BudgetControl/ToggleAccountCodeActive
        [HttpPost]
        public async Task<IActionResult> ToggleAccountCodeActive([FromBody] ToggleActiveRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _budgetControlService.ToggleAccountCodeActiveAsync(req.AccountCode, req.IsActive, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/CreateMapping
        [HttpPost]
        public async Task<IActionResult> CreateMapping([FromBody] ManageMappingRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _budgetControlService.CreateGlDeptMappingAsync(req.AccountCode, req.DeptCmb2Code, req.IsActive, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UpdateMapping
        [HttpPost]
        public async Task<IActionResult> UpdateMapping([FromBody] ManageMappingRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied." });

            if (!req.MapGlDeptId.HasValue)
                return Json(new { success = false, message = "Mapping ID is required." });

            var (success, message) = await _budgetControlService.UpdateGlDeptMappingAsync(req.MapGlDeptId.Value, req.AccountCode, req.DeptCmb2Code, req.IsActive, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/DeleteMapping
        [HttpPost]
        public async Task<IActionResult> DeleteMapping([FromBody] DeleteMappingRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _budgetControlService.DeleteGlDeptMappingAsync(req.MapGlDeptId, employeeId);
            return Json(new { success, message });
        }

        // ── OT Dashboard CRUD (moved from OtApiController) ──

        // POST /BudgetControl/SaveOtWeekActual
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekActual([FromBody] List<OtActualSaveRow> rows)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsHrUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _budgetControlService.SaveOtWeekActualAsync(rows, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/FreezeOt
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FreezeOt([FromBody] OtFreezeRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.FreezeOtAsync(req, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UnfreezeOt
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnfreezeOt([FromBody] OtFreezeRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.UnFreezeOtAsync(req, employeeId);
            return Json(new { success, message });
        }

        // ── OT Plan CRUD (moved from OtApiController — currently unused by any view) ──

        // POST /BudgetControl/SaveOtPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtPlan([FromBody] OtSavePlanRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsHrUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _budgetControlService.SaveOtPlanAsync(
                req.Year, req.Month, req.DeptCode, req.Rows, employeeId);

            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtMonthActual
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtMonthActual([FromBody] OtMonthActualSaveRow row)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsHrUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _budgetControlService.SaveOtMonthActualAsync(row, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/ReviseOtPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReviseOtPlan([FromBody] OtReviseRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsHrUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _budgetControlService.ReviseOtPlanAsync(req, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtPlanRevision
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtPlanRevision([FromBody] OtPlanRevisionSaveRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsHrUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR only." });

            var (success, message) = await _budgetControlService.SavePlanRevisionAsync(req, employeeId);
            return Json(new { success, message });
        }
    }

    public class OtSavePlanRequest
    {
        public int    Year    { get; set; }
        public int    Month   { get; set; }
        public string DeptCode { get; set; } = string.Empty;
        public List<OtPlanSaveRow> Rows { get; set; } = new();
    }

    public class ToggleActiveRequest
    {
        public string AccountCode { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class ManageMappingRequest
    {
        public int? MapGlDeptId { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string DeptCmb2Code { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class DeleteMappingRequest
    {
        public int MapGlDeptId { get; set; }
    }

    public class SaveRemarkRequest
    {
        public int     ExpenseId { get; set; }
        public string? Remark    { get; set; }
    }

    public class SaveRevisionsRequest
    {
        public Dictionary<int, decimal> Revisions { get; set; } = new();
    }

    public class FreezeMonthRequest
    {
        public int Year  { get; set; }
        public int Month { get; set; }
    }
}
