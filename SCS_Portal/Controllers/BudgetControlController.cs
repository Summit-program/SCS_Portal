using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models.BudgetControl;
using SCS_Portal.Models.Shared;
using SCS_Portal.Services.BudgetControl;
using SCS_Portal.Services.BudgetControl.Expenses;
using SCS_Portal.Services.BudgetControl.Gl;
using SCS_Portal.Services.BudgetControl.Ot;
using SCS_Portal.Services.BudgetControl.PdPlan;
using SCS_Portal.Services.BudgetControl.DeptScope;

namespace SCS_Portal.Controllers
{
    [RequireSession]
    public class BudgetControlController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IOtService _otService;
        private readonly IGlService _glService;
        private readonly IPdPlanService _pdPlanService;
        private readonly IExpensesService _expensesService;
        private readonly IBudgetScopeService _scopeService;

        public BudgetControlController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IOtService otService, IGlService glService, IPdPlanService pdPlanService, IExpensesService expensesService, IBudgetScopeService scopeService) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
            _otService = otService;
            _glService = glService;
            _pdPlanService = pdPlanService;
            _expensesService = expensesService;
            _scopeService = scopeService;
        }

        // Who may open each page comes from the permission code on its MasMenuItem row
        // (Manage Menu), enforced by BaseController.OnActionExecuting. Inside a page, the
        // Accounting-only tools are gated on BudgetControl.AFAuth — see ViewBag.AFAuth below.

        [SkipRequireSession]
        public IActionResult Summary()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.AFAuth = HasPermission(BudgetPermissionCodes.AFAuth);
            return View();
        }

        [SkipRequireSession]
        public async Task<IActionResult> Expenses()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.AFAuth = HasPermission(BudgetPermissionCodes.AFAuth);
            ViewData["deptList"] = await _expensesService.GetExpensesPageDataAsync();
            return View();
        }

        // Returns a spreadsheet, not JSON — a signed-out caller gets 401 so the browser does not
        // save an error body under an .xlsx name.
        [SessionExpiredAsUnauthorized]
        [HttpGet]
        public async Task<IActionResult> ExportExpenses([FromQuery] ExpensesExportParams p)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
            {
                var (deptCode, _, _) = await _scopeService.GetPersonDeptCodeAsync(EmployeeId);
                p.DeptCode = deptCode ?? string.Empty;
            }

            try
            {
                var (bytes, fileName) = await _expensesService.ExportExpensesAsync(p);
                return File(
                    bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // Annual expense plan grid — data (dept scoping) resolved server-side by the API.
        [SkipRequireSession]
        public IActionResult ExpensesPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.AFAuth = HasPermission(BudgetPermissionCodes.AFAuth);
            return View();
        }

        [SkipRequireSession]
        public IActionResult GLManagement()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            return View();
        }

        // OT Plan's functionality (create/edit/revise plan) has moved into OTDashboard — keep the old
        // route alive as a redirect so existing links/bookmarks still land somewhere useful.
        [SkipRequireSession]
        public IActionResult OTPlan()
        {
            return RedirectToAction("OTDashboard");
        }

        // Reaching this page already requires BudgetControl.AFAuth (menu permission), so the
        // view renders every tool unconditionally — the writes stay guarded server-side.
        [SkipRequireSession]
        public IActionResult OTDashboard()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            return View();
        }

        [SkipRequireSession]
        public IActionResult PDPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.AFAuth = HasPermission(BudgetPermissionCodes.AFAuth);
            return View();
        }

        [SkipRequireSession]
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
            var (success, message) = await _expensesService.SaveRemarkAsync(
                req.ExpenseId,
                req.MapGlDeptId,
                req.Year,
                req.Month,
                req.Remark,
                EmployeeId,
                HasPermission(BudgetPermissionCodes.AFAuth));
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveRevisions
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRevisions([FromBody] SaveRevisionsRequest req)
        {
            var (success, message) = await _expensesService.SaveRevisionsAsync(req.RevisionItems, EmployeeId, HasPermission(BudgetPermissionCodes.AFAuth), req.BudgetPlans);
            return Json(new { success, message });
        }

        // POST /BudgetControl/FreezeExpenseMonth
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FreezeExpenseMonth([FromBody] FreezeMonthRequest req)
        {
            var (success, message) = await _expensesService.FreezeMonthAsync(req.Year, req.Month, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UnfreezeExpenseMonth
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnfreezeExpenseMonth([FromBody] FreezeMonthRequest req)
        {
            var (success, message) = await _expensesService.UnfreezeMonthAsync(req.Year, req.Month, EmployeeId);
            return Json(new { success, message });
        }

        // ── Manage Account Codes CRUD (moved from BudgetControlApiController) ──

        // POST /BudgetControl/ToggleAccountCodeActive
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAccountCodeActive([FromBody] ToggleActiveRequest req)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _glService.ToggleAccountCodeActiveAsync(req.AccountCode, req.IsActive, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/ToggleMappingActive — ปิด/เปิดเฉพาะแผนกเดียว (mapping ใบเดียว)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMappingActive([FromBody] ToggleMappingActiveRequest req)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _glService.ToggleMappingActiveAsync(req.MapGlDeptId, req.IsActive, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/CreateMapping
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateMapping([FromBody] ManageMappingRequest req)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _glService.CreateGlDeptMappingAsync(req.AccountCode, req.DeptCmb2Code, req.IsActive, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UpdateMapping
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateMapping([FromBody] ManageMappingRequest req)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied." });

            if (!req.MapGlDeptId.HasValue)
                return Json(new { success = false, message = "Mapping ID is required." });

            var (success, message) = await _glService.UpdateGlDeptMappingAsync(req.MapGlDeptId.Value, req.AccountCode, req.DeptCmb2Code, req.IsActive, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/DeleteMapping
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMapping([FromBody] DeleteMappingRequest req)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied." });

            var (success, message) = await _glService.DeleteGlDeptMappingAsync(req.MapGlDeptId, EmployeeId);
            return Json(new { success, message });
        }

        // ── OT Dashboard CRUD (moved from OtApiController) ──

        /// <summary>
        /// OT dashboard editing used to be open to HR and Accounting alike. Both now come
        /// through the single BudgetControl.AFAuth permission — grant it to the HR staff who
        /// key the figures in as well as to Accounting.
        /// </summary>

        // POST /BudgetControl/SaveOtWeekActual
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekActual([FromBody] List<OtActualSaveRow> rows)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _otService.SaveOtWeekActualAsync(rows, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/FreezeOt
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FreezeOt([FromBody] OtFreezeRequest req)
        {
            var (success, message) = await _otService.FreezeOtAsync(req, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UnfreezeOt
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnfreezeOt([FromBody] OtFreezeRequest req)
        {
            var (success, message) = await _otService.UnFreezeOtAsync(req, EmployeeId);
            return Json(new { success, message });
        }

        // ── PD Plan Freeze / Unfreeze ─────────────────────────────────────────
        // Closing the month is what stops a later Odoo sync from moving figures that have
        // already been reported — an MO cancelled after the close would otherwise change them.

        // POST /BudgetControl/FreezePdPlan
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FreezePdPlan([FromBody] FreezeMonthRequest req)
        {
            var (success, message) = await _pdPlanService.FreezePdPlanAsync(req, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/UnfreezePdPlan
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnfreezePdPlan([FromBody] FreezeMonthRequest req)
        {
            var (success, message) = await _pdPlanService.UnfreezePdPlanAsync(req, EmployeeId);
            return Json(new { success, message });
        }

        // ── OT Plan / Revise (inline weekly-tab editing) ──────────────────────

        // POST /BudgetControl/SaveOtWeekPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekPlan([FromBody] List<OtWeekPlanSaveRow> rows)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _otService.SaveOtWeekPlanAsync(rows, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtMonthActual
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtMonthActual([FromBody] OtMonthActualSaveRow row)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _otService.SaveOtMonthActualAsync(row, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtMonthRemark — Monthly Overview "Comment Actual" autosave
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtMonthRemark([FromBody] OtMonthRemarkSaveRow row)
        {
            // HR and Accounting both explain the month's figures, and a frozen month is still
            // commentable — freezing locks the numbers, not the explanation.
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _otService.SaveOtMonthRemarkAsync(row, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveOtWeekRemark — Weekly Wk1-4 tab "Comment" autosave
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekRemark([FromBody] OtWeekRemarkSaveRow row)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _otService.SaveOtWeekRemarkAsync(row, EmployeeId);
            return Json(new { success, message });
        }

        // ── OT Week Date Config (Accounting-owned) ────────────────────────────

        // POST /BudgetControl/SaveOtWeekConfig
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOtWeekConfig([FromBody] OtWeekConfigSaveRequest request)
        {
            var (success, message) = await _otService.SaveOtWeekConfigAsync(request, EmployeeId);
            return Json(new { success, message });
        }

        // ── OT Import (budget workbook) — HR and Accounting, never on a frozen period ──

        // POST /BudgetControl/PreviewOtImport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PreviewOtImport(IFormFile file, int year, int month)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, preview, message) = await _otService.PreviewOtImportAsync(file, year, month);
            return Json(new { success, preview, message });
        }

        // POST /BudgetControl/ConfirmOtImport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmOtImport([FromBody] OtImportPreview preview)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Access denied. HR or Accounting only." });

            var (success, message) = await _otService.ConfirmOtImportAsync(preview, EmployeeId);
            return Json(new { success, message });
        }

        // ── Sale & PD Plan — inline Plan save (open to every viewer of the page) ──

        // POST /BudgetControl/SavePdPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePdPlan([FromBody] SavePdPlanRequest request)
        {
            var (success, message) = await _pdPlanService.SavePdPlanAsync(
                request, EmployeeId, HasPermission(BudgetPermissionCodes.PdPlanEditAll));
            return Json(new { success, message });
        }

        // POST /BudgetControl/SaveFrozenPdPlanActual — Accounting-only Actual correction after
        // the month is frozen. SavePdPlan rejects every write to a frozen month, so corrections
        // come through here instead (mirrors SaveFrozenActual on Expenses).
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFrozenPdPlanActual([FromBody] SaveFrozenPdPlanActualRequest request)
        {
            var (success, message) = await _pdPlanService.SaveFrozenPdPlanActualAsync(request, EmployeeId, HasPermission(BudgetPermissionCodes.AFAuth));
            return Json(new { success, message });
        }

        // ── Sale & PD Plan Week Date Config (Accounting-owned) ────────────────

        // POST /BudgetControl/SaveBudgetWeekConfig
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBudgetWeekConfig([FromBody] BudgetWeekConfigSaveRequest request)
        {
            var (success, message) = await _pdPlanService.SaveBudgetWeekConfigAsync(request, EmployeeId);
            return Json(new { success, message });
        }

        // GET /BudgetControl/GetBudgetCategoriesForManage
        [RequireAccounting]
        [HttpGet]
        public async Task<IActionResult> GetBudgetCategoriesForManage()
        {
            var categories = await _pdPlanService.GetBudgetCategoriesForManageAsync();
            var deptOptions = await _pdPlanService.GetPdPlanEditDepartmentsAsync();

            return Json(new
            {
                success = true,
                categories,
                deptOptions
            });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBudgetCategorySettings([FromBody] SaveBudgetCategorySettingsRequest request)
        {
            var (success, message) =
                await _pdPlanService.SaveBudgetCategorySettingsAsync(request, EmployeeId);

            return Json(new
            {
                success,
                message
            });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBudgetCategory([FromBody] CreateBudgetCategoryRequest? request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Invalid category request." });
            }

            var (success, message) = await _pdPlanService.CreateBudgetCategoryAsync(request.Name, request.EditDeptCode, EmployeeId);
            return Json(new { success, message });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBudgetItem([FromBody] CreateBudgetItemRequest? request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message) = await _pdPlanService.CreateBudgetItemAsync(request.CategoryId, request.Name, request.EditDeptCodes, EmployeeId);
            return Json(new { success, message });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RenameBudgetItem([FromBody] RenameBudgetItemRequest? request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message) = await _pdPlanService.RenameBudgetItemAsync(request.ItemId, request.Name, EmployeeId);
            return Json(new { success, message });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBudgetItemUnits([FromBody] UpdateBudgetItemUnitsRequest? request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message, rows) = await _pdPlanService.UpdateBudgetItemUnitsAsync(request.ItemId, request.Rows, EmployeeId);
            return Json(new { success, message, rows });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBudgetItemRowMapping([FromBody] UpdateBudgetItemRowMappingRequest? request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Invalid mapping request." });
            }

            var (success, message) = await _pdPlanService.UpdateBudgetItemRowMappingAsync(request, EmployeeId);
            return Json(new { success, message });
        }

        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBudgetItem([FromBody] DeleteBudgetItemRequest? request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Invalid item request." });
            }

            var (success, message) = await _pdPlanService.DeleteBudgetItemAsync(request.ItemId, EmployeeId);
            return Json(new { success, message });
        }

        // ── Annual Expenses Plan (moved from BudgetControlApiController per README: CRUD stays in the MVC controller) ──

        // POST /BudgetControl/CreateExpensesPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateExpensesPlan([FromBody] CreateExpensesPlan request)
        {
            var (success, message) = await _expensesService.CreateExpensesPlanAsync(request, EmployeeId);
            return Json(new { success, message });
        }

        // POST /BudgetControl/PreviewExpensePlanImport — department workbook, no database writes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PreviewExpensePlanImport(IFormFile file, int year, [FromForm] List<int>? months)
        {
            var (success, preview, message) = await _expensesService.PreviewExpensePlanImportAsync(file, year, EmployeeId, months);
            return Json(new { success, preview, message });
        }

        // POST /BudgetControl/ConfirmExpensePlanImport — re-validates workbook then writes approved changes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmExpensePlanImport(IFormFile file, int year, [FromForm] List<ExpensePlanImportCommentInput>? comments, [FromForm] List<int>? months)
        {
            var (success, message) = await _expensesService
                .ConfirmExpensePlanImportAsync(file, year, EmployeeId, comments, months);
            return Json(new { success, message });
        }

        // POST /BudgetControl/SetExpensePlanFreeze
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetExpensePlanFreeze([FromBody] ExpensePlanFreezeRequest request)
        {
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
                return Json(new { success = false, message = "Only Accounting can freeze or unfreeze the Annual Plan." });

            var (success, message) = await _expensesService.SetExpensePlanFreezeAsync(
                request.Year,
                request.IsPlanFrozen,
                EmployeeId,
                HasPermission(BudgetPermissionCodes.AFAuth));

            return Json(new { success, message });
        }

        // ── Actual import & frozen-Actual edit (moved from BudgetControlApiController) ──

        // POST /BudgetControl/ImportPdPlanActual — weekly Sale Forecast sync from Odoo (Accounting only)
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportPdPlanActual([FromBody] ImportExpenseActualRequest req)
        {
            try
            {
                var result = await _pdPlanService.SyncPdPlanActualAsync(req.Year, req.Month, EmployeeId);
                return Json(new { success = result.Success, result.Message, result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
            }
        }

        // POST /BudgetControl/ImportExpenseActual — monthly Actual sync from Odoo analytic lines (Accounting only)
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportExpenseActual([FromBody] ImportExpenseActualRequest req)
        {
            try
            {
                var result = await _expensesService.ImportExpenseActualAsync(req.Year, req.Month, EmployeeId);
                return Json(new { success = result.Success, result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // POST /BudgetControl/SaveFrozenActual — Accounting-only Actual override on a frozen month
        [RequireAccounting]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFrozenActual([FromBody] SaveFrozenActualRequest req)
        {
            var (success, message) = await _expensesService.SaveFrozenActualAsync(
                req.ExpenseId,
                req.MapGlDeptId,
                req.Year,
                req.Month,
                req.Actual,
                EmployeeId,
                HasPermission(BudgetPermissionCodes.AFAuth));

            return Json(new { success, message });
        }
    }
}
