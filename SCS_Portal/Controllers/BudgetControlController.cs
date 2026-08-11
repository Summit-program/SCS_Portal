using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.BudgetControl;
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

        public IActionResult Summary()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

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

            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            ViewData["isAccounting"] = !string.IsNullOrWhiteSpace(employeeId) && await _budgetControlService.IsAccountingUserAsync(employeeId);
            ViewData["deptList"] = deptList;
            return View();
        }

        // Annual expense plan grid — data (dept scoping) resolved server-side by the API.
        public async Task<IActionResult> ExpensesPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            ViewData["isAccounting"] = !string.IsNullOrWhiteSpace(employeeId) && await _budgetControlService.IsAccountingUserAsync(employeeId);
            return View();
        }

        // Company-wide rollup by Odoo GL group — Accounting only, same scope as AccountCodeManage.
        public async Task<IActionResult> COGS()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);

            if (string.IsNullOrWhiteSpace(employeeId) || !await _budgetControlService.IsAccountingUserAsync(employeeId))
                return RedirectToAction("Index", "Home");

            return View();
        }

        public IActionResult AccountCodeManage()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            return View("GLManagement");
        }

        // OT Plan's functionality (create/edit/revise plan) has moved into OTDashboard — keep the old
        // route alive as a redirect so existing links/bookmarks still land somewhere useful.
        public IActionResult OTPlan()
        {
            return RedirectToAction("OTDashboard");
        }

        public async Task<IActionResult> OTDashboard()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            var isHr = !string.IsNullOrWhiteSpace(employeeId) && await _budgetControlService.IsHrUserAsync(employeeId);
            var isAccounting = !string.IsNullOrWhiteSpace(employeeId) && await _budgetControlService.IsAccountingUserAsync(employeeId);

            if (!isHr && !isAccounting)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewData["isHr"] = isHr;
            ViewData["isAccounting"] = isAccounting;
            return View();
        }

        public async Task<IActionResult> PDPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);

            if (string.IsNullOrWhiteSpace(employeeId)) return RedirectToAction("Login", "Home");

            ViewData["isAccounting"] = await _budgetControlService.IsAccountingUserAsync(employeeId);

            return View();
        }

        public IActionResult ExecutiveSummary()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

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

            var (success, message) = await _budgetControlService.SaveRemarkAsync(
                req.ExpenseId,
                req.MapGlDeptId,
                req.Year,
                req.Month,
                req.Remark,
                employeeId);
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

            var (success, message) = await _budgetControlService.SaveRevisionsAsync(req.RevisionItems, employeeId, req.BudgetPlans);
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

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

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

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.UnfreezeMonthAsync(req.Year, req.Month, employeeId);
            return Json(new { success, message });
        }

        // ── Manage Account Codes CRUD (moved from BudgetControlApiController) ──

        // POST /BudgetControl/ToggleAccountCodeActive
        [HttpPost]
        [ValidateAntiForgeryToken]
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

        // POST /BudgetControl/ToggleMappingActive — ปิด/เปิดเฉพาะแผนกเดียว (mapping ใบเดียว)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMappingActive([FromBody] ToggleMappingActiveRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _budgetControlService.ToggleMappingActiveAsync(req.MapGlDeptId, req.IsActive, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/CreateMapping
        [HttpPost]
        [ValidateAntiForgeryToken]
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
        [ValidateAntiForgeryToken]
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
        [ValidateAntiForgeryToken]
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

        /// <summary>
        /// OT dashboard editing is open to HR and Accounting alike — HR keys the figures in,
        /// Accounting corrects them while closing the period. Freeze/UnFreeze and the week
        /// date config stay Accounting-only.
        /// </summary>
        private async Task<bool> CanEditOtAsync(string employeeId)
            => await _budgetControlService.IsHrUserAsync(employeeId)
            || await _budgetControlService.IsAccountingUserAsync(employeeId);

        // POST /BudgetControl/SaveOtWeekActual
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekActual([FromBody] List<OtActualSaveRow> rows)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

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

        // ── PD Plan Freeze / Unfreeze ─────────────────────────────────────────
        // Closing the month is what stops a later Odoo sync from moving figures that have
        // already been reported — an MO cancelled after the close would otherwise change them.

        // POST /BudgetControl/FreezePdPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FreezePdPlan([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.FreezePdPlanAsync(req, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UnfreezePdPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnfreezePdPlan([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.UnfreezePdPlanAsync(req, employeeId);
            return Json(new { success, message });
        }

        // ── OT Plan / Revise (inline weekly-tab editing) ──────────────────────

        // POST /BudgetControl/SaveOtWeekPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekPlan([FromBody] List<OtWeekPlanSaveRow> rows)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _budgetControlService.SaveOtWeekPlanAsync(rows, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtWeekRevise
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekRevise([FromBody] List<OtWeekReviseSaveRow> rows)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _budgetControlService.SaveOtWeekReviseAsync(rows, employeeId);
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

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _budgetControlService.SaveOtMonthActualAsync(row, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtMonthRemark — Monthly Overview "Comment Actual" autosave
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtMonthRemark([FromBody] OtMonthRemarkSaveRow row)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            // HR and Accounting both explain the month's figures, and a frozen month is still
            // commentable — freezing locks the numbers, not the explanation.
            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _budgetControlService.SaveOtMonthRemarkAsync(row, employeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtWeekRemark — Weekly Wk1-4 tab "Comment" autosave
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekRemark([FromBody] OtWeekRemarkSaveRow row)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _budgetControlService.SaveOtWeekRemarkAsync(row, employeeId);
            return Json(new { success, message });
        }

        // ── OT Week Date Config (Accounting-owned) ────────────────────────────

        // POST /BudgetControl/SaveOtWeekConfig
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekConfig([FromBody] OtWeekConfigSaveRequest request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.SaveOtWeekConfigAsync(request, employeeId);
            return Json(new { success, message });
        }

        // ── OT Import (budget workbook) — HR and Accounting, never on a frozen period ──

        // POST /BudgetControl/PreviewOtImport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PreviewOtImport(IFormFile file, int year, int month)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, preview, message) = await _budgetControlService.PreviewOtImportAsync(file, year, month);
            return Json(new { success, preview, message });
        }

        // POST /BudgetControl/ConfirmOtImport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmOtImport([FromBody] OtImportPreview preview)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await CanEditOtAsync(employeeId))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _budgetControlService.ConfirmOtImportAsync(preview, employeeId);
            return Json(new { success, message });
        }

        // ── Sale & PD Plan — inline Plan save (open to every viewer of the page) ──

        // POST /BudgetControl/SavePdPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePdPlan([FromBody] SavePdPlanRequest request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            var (success, message) = await _budgetControlService.SavePdPlanAsync(request, employeeId);
            return Json(new { success, message });
        }

        // ── Sale & PD Plan Week Date Config (Accounting-owned) ────────────────

        // POST /BudgetControl/SaveBudgetWeekConfig
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBudgetWeekConfig([FromBody] BudgetWeekConfigSaveRequest request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.SaveBudgetWeekConfigAsync(request, employeeId);
            return Json(new { success, message });
        }

        // GET /BudgetControl/GetBudgetCategoriesForManage
        [HttpGet]
        public async Task<IActionResult> GetBudgetCategoriesForManage()
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }
            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            var categories = await _budgetControlService.GetBudgetCategoriesForManageAsync();
            var deptOptions = await _budgetControlService.GetPdPlanEditDepartmentsAsync();

            return Json(new
            {
                success = true,
                categories,
                deptOptions
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBudgetCategorySettings([FromBody] SaveBudgetCategorySettingsRequest request)
        {
            var employeeId = HttpContext.Session
                .GetString(Constants.SessionKeys.EmployeeId);

            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            var (success, message) =
                await _budgetControlService.SaveBudgetCategorySettingsAsync(request, employeeId);

            return Json(new
            {
                success,
                message
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBudgetCategory([FromBody] CreateBudgetCategoryRequest? request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            if (request == null)
            {
                return Json(new { success = false, message = "Invalid category request." });
            }

            var (success, message) = await _budgetControlService.CreateBudgetCategoryAsync(request.Name, request.EditDeptCode, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBudgetItem([FromBody] CreateBudgetItemRequest? request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message) = await _budgetControlService.CreateBudgetItemAsync(request.CategoryId, request.Name, request.EditDeptCodes, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RenameBudgetItem([FromBody] RenameBudgetItemRequest? request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message) = await _budgetControlService.RenameBudgetItemAsync(request.ItemId, request.Name, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBudgetItemUnits([FromBody] UpdateBudgetItemUnitsRequest? request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message, rows) = await _budgetControlService.UpdateBudgetItemUnitsAsync(request.ItemId, request.Rows, employeeId);
            return Json(new { success, message, rows });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBudgetItemRowMapping([FromBody] UpdateBudgetItemRowMappingRequest? request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            if (request == null)
            {
                return Json(new { success = false, message = "Invalid mapping request." });
            }

            var (success, message) = await _budgetControlService.UpdateBudgetItemRowMappingAsync(request, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBudgetItem([FromBody] DeleteBudgetItemRequest? request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return Json(new { success = false, message = "Session expired." });
            }

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
            {
                return Json(new { success = false, message = "Access denied. Accounting only." });
            }

            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message) = await _budgetControlService.DeleteBudgetItemAsync(request.ItemId, employeeId);
            return Json(new { success, message });
        }

        // ── Annual Expenses Plan (moved from BudgetControlApiController per README: CRUD stays in the MVC controller) ──

        // POST /BudgetControl/CreateExpensesPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateExpensesPlan([FromBody] CreateExpensesPlan request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (deptCode, _, _) = await _budgetControlService.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(deptCode))
                return Json(new { success = false, message = "ไม่พบแผนกของผู้ใช้งาน" });

            var (success, message) = await _budgetControlService.CreateExpensesPlanAsync(request, employeeId, deptCode);
            return Json(new { success, message });
        }

        // POST /BudgetControl/PreviewExpensePlanImport — department workbook, no database writes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PreviewExpensePlanImport(IFormFile file, int year, [FromForm] List<int>? months)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (deptCode, _, _) = await _budgetControlService.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(deptCode))
                return Json(new { success = false, message = "Your department could not be identified." });

            var (success, preview, message) = await _budgetControlService.PreviewExpensePlanImportAsync(file, year, deptCode, months);
            return Json(new { success, preview, message });
        }

        // POST /BudgetControl/ConfirmExpensePlanImport — re-validates workbook then writes approved changes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmExpensePlanImport(IFormFile file, int year, [FromForm] List<ExpensePlanImportCommentInput>? comments, [FromForm] List<int>? months)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            var (deptCode, _, _) = await _budgetControlService.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(deptCode))
                return Json(new { success = false, message = "Your department could not be identified." });

            var (success, message) = await _budgetControlService
                .ConfirmExpensePlanImportAsync(file, year, deptCode, employeeId, comments, months);
            return Json(new { success, message });
        }

        // GET /BudgetControl/DownloadExpensePlanTemplate — current department only
        [HttpGet]
        public async Task<IActionResult> DownloadExpensePlanTemplate(int year)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            var (deptCode, deptName, _) = await _budgetControlService.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(deptCode))
                return BadRequest("Your department could not be identified.");

            var export = await _budgetControlService.ExportExpensePlanTemplateAsync(year, deptCode, deptName);
            if (!export.Success || export.Bytes == null)
                return BadRequest(export.Message);

            return File(export.Bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", export.FileName);
        }

        // POST /BudgetControl/SetExpensePlanFreeze
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetExpensePlanFreeze([FromBody] ExpensePlanFreezeRequest request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Only Accounting can freeze or unfreeze the Annual Plan." });

            var (success, message) = await _budgetControlService.SetExpensePlanFreezeAsync(
                request.Year,
                request.IsPlanFrozen,
                employeeId);

            return Json(new { success, message });
        }

        // ── Actual import & frozen-Actual edit (moved from BudgetControlApiController) ──

        // POST /BudgetControl/ImportPdPlanActual — weekly Sale Forecast sync from Odoo (Accounting only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportPdPlanActual([FromBody] ImportExpenseActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            if (req.Year <= 0 || req.Month < 1 || req.Month > 12)
                return Json(new { success = false, message = "Invalid year or month." });

            try
            {
                var result = await _budgetControlService.SyncPdPlanActualAsync(req.Year, req.Month, employeeId);
                return Json(new { success = result.Success, result.Message, result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
            }
        }

        // POST /BudgetControl/ImportExpenseActual — monthly Actual sync from Odoo analytic lines (Accounting only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportExpenseActual([FromBody] ImportExpenseActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            if (req.Year <= 0 || req.Month < 1 || req.Month > 12)
                return Json(new { success = false, message = "Invalid year or month." });

            try
            {
                if (await _budgetControlService.IsExpenseMonthFrozenAsync(req.Year, req.Month))
                {
                    return Json(new
                    {
                        success = false,
                        message = "This month is frozen. Unfreeze it before syncing Actual."
                    });
                }

                var result = await _budgetControlService.ImportExpenseActualAsync(req.Year, req.Month, employeeId);
                return Json(new { success = result.Success, result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // POST /BudgetControl/SaveFrozenActual — Accounting-only Actual override on a frozen month
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFrozenActual([FromBody] SaveFrozenActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Json(new { success = false, message = "Session expired. Please log in again." });

            if (!await _budgetControlService.IsAccountingUserAsync(employeeId))
                return Json(new { success = false, message = "Access denied. Accounting only." });

            var (success, message) = await _budgetControlService.SaveFrozenActualAsync(
                req.ExpenseId,
                req.MapGlDeptId,
                req.Year,
                req.Month,
                req.Actual,
                employeeId);

            return Json(new { success, message });
        }
    }
    public class ToggleActiveRequest
    {
        public string AccountCode { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class ToggleMappingActiveRequest
    {
        public int MapGlDeptId { get; set; }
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

}
