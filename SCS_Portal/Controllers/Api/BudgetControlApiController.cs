using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Models.BudgetControl;
using SCS_Portal.Services.BudgetControl;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/budget")]
    [ApiController]
    public class BudgetControlApiController : BaseController
    {
        private readonly IBudgetControlService _service;
        private readonly IGlAccountService _glAccountService;
        private readonly ICommentAiService _commentAiService;

        public BudgetControlApiController(
            IBudgetControlService service,
            IGlAccountService glAccountService,
            ICommentAiService commentAiService,
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context)
            : base(config, tigercontext, s1context)
        {
            _service = service;
            _glAccountService = glAccountService;
            _commentAiService = commentAiService;
        }

        // POST api/budget/account-descriptions?forceRefresh=true
        [HttpPost("account-descriptions")]
        public async Task<IActionResult> GetAccountDescriptions([FromBody] List<string> codes, [FromQuery] bool forceRefresh = false)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var results = await _glAccountService.GetAccountNamesAsync(codes, forceRefresh);
            return Ok(results.ToDictionary(
                kvp => kvp.Key,
                kvp => new { name = kvp.Value.name, nameTh = kvp.Value.nameTh }
            ));
        }

        // GET api/budget/account-codes?year=2026&month=6
        [HttpGet("account-codes")]
        public async Task<IActionResult> AccountCodes([FromQuery] int? year, [FromQuery] int? month)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            if (year.HasValue && month.HasValue)
            {
                return Ok(await _service.GetAccountCodesTableAsync(year.Value, month.Value));
            }
            return Ok(await _service.GetAccountCodesAsync());
        }

        // GET api/budget/expenses-table?Year=2026&Month=3&DeptCode=FIN
        [HttpGet("expenses-table")]
        public async Task<IActionResult> ExpensesTable([FromQuery] ExpensesTableParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var (deptCode, deptName, _) = await _service.GetPersonDeptCodeAsync(employeeId);
            var isAccounting = (deptCode != null && deptCode.EndsWith("AF", StringComparison.OrdinalIgnoreCase))
                            || deptName == "บัญชีและการเงิน";

            if (!isAccounting)
                p.DeptCode = deptCode ?? string.Empty;

            var result = await _service.GetExpensesTableAsync(p);
            return Ok(result);
        }

        // GET api/budget/gl-group-summary?Year=2026&Month=3
        [HttpGet("gl-group-summary")]
        public async Task<IActionResult> GlGroupSummary([FromQuery] GlGroupSummaryParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var result = await _service.GetGlGroupSummaryAsync(p);
            return Ok(result);
        }

        // ── Expense Plan (annual plan grid — scoped to the user's own dept) ───────
        // GET api/budget/expenses-plan?year=2026
        [HttpGet("expenses-plan")]
        public async Task<IActionResult> ExpensesPlan([FromQuery] int? year)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var (deptCode, _, deptNameE) = await _service.GetPersonDeptCodeAsync(employeeId);

            var p = new ExpensesPlanParams
            {
                Year = year ?? DateTime.Now.Year,
                DeptCode = deptCode ?? string.Empty,
                DeptName = deptNameE ?? string.Empty
            };

            return Ok(await _service.GetExpensesPlanAsync(p));
        }

        // POST api/budget/create-expenses-plan
        [HttpPost("create-expenses-plan")]
        public async Task<IActionResult> CreateExpensesPlan([FromBody] CreateExpensesPlan request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var (deptCode, _, _) = await _service.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(deptCode))
                return Ok(new { success = false, message = "ไม่พบแผนกของผู้ใช้งาน" });

            var (success, message) = await _service.CreateExpensesPlanAsync(request, employeeId, deptCode);
            return Ok(new { success, message });
        }

        // POST api/budget/expense-plan-freeze
        [HttpPost("expense-plan-freeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetExpensePlanFreeze([FromBody] ExpensePlanFreezeRequest request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var (success, message) = await _service.SetExpensePlanFreezeAsync(
                request.Year,
                request.IsPlanFrozen,
                employeeId);

            return Ok(new { success, message });
        }

        // ── Sale & PD Plan (budget-vs-actual worksheet) ────────────────────────
        // GET api/budget/pd-plan?year=2026&month=6
        [HttpGet("pd-plan")]
        public async Task<IActionResult> PdPlan([FromQuery] int? year, [FromQuery] int? month)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var p = new PdPlanParams
            {
                Year = year ?? DateTime.Now.Year,
                Month = month ?? DateTime.Now.Month
            };

            return Ok(await _service.GetPdPlanAsync(p, employeeId));
        }

        // ── PD Plan Actual (weekly Sale Forecast import from Odoo — Accounting only) ──
        // POST api/budget/import-pdplan-actual
        [HttpPost("import-pdplan-actual")]
        public async Task<IActionResult> ImportPdPlanActual([FromBody] ImportExpenseActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            if (req.Year <= 0 || req.Month < 1 || req.Month > 12)
            {
                return Ok(new { success = false, message = "Invalid year or month." });
            }

            try
            {
                var result = await _service.SyncPdPlanActualAsync(req.Year, req.Month, employeeId);
                return Ok(new { success = result.Success, result.Message, result });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
            }
        }

        // ── Executive Summary (rollup of PD Plan — current vs comparison month) ──
        // GET api/budget/executive-summary?year=2026&month=6&compareYear=2026&compareMonth=5
        // compareYear/compareMonth omitted → previous month.
        [HttpGet("executive-summary")]
        public async Task<IActionResult> ExecutiveSummary([FromQuery] int? year, [FromQuery] int? month,
            [FromQuery] int? compareYear, [FromQuery] int? compareMonth)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var p = new ExecutiveSummaryParams
            {
                Year = year ?? DateTime.Now.Year,
                Month = month ?? DateTime.Now.Month,
                CompareYear = compareYear,
                CompareMonth = compareMonth
            };

            return Ok(await _service.GetExecutiveSummaryAsync(p, employeeId));
        }

        // ── Expense Actual (import/preview from Odoo analytic lines — Accounting only) ──
        // POST api/budget/import-expense-actual
        [HttpPost("import-expense-actual")]
        public async Task<IActionResult> ImportExpenseActual([FromBody] ImportExpenseActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            if (req.Year <= 0 || req.Month < 1 || req.Month > 12)
            {
                return Ok(new { success = false, message = "Invalid year or month." });
            }

            try
            {
                if (await _service.IsExpenseMonthFrozenAsync(req.Year, req.Month))
                {
                    return Ok(new
                    {
                        success = false,
                        message = "This month is frozen. Unfreeze it before syncing Actual."
                    });
                }

                var result = await _service.ImportExpenseActualAsync(req.Year, req.Month, employeeId);
                return Ok(new { success = true, result });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, message = ex.Message });
            }
        }

        // POST api/budget/expense-actual-preview
        [HttpPost("expense-actual-preview")]
        public async Task<IActionResult> ExpenseActualPreview([FromBody] ImportExpenseActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            if (req.Year <= 0 || req.Month < 1 || req.Month > 12)
            {
                return Ok(new { success = false, message = "Invalid year or month." });
            }

            try
            {
                var rows = await _service.PreviewExpenseActualAsync(req.Year, req.Month);
                return Ok(new { success = true, year = req.Year, month = req.Month, rows });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, message = ex.Message });
            }
        }

        // ── Manage Mappings ───────────────────────────────────────────────────────
        // GET api/budget/manage/accounts
        [HttpGet("manage/accounts")]
        public async Task<IActionResult> GetManageAccounts()
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            return Ok(await _service.GetGlDeptMappingsAsync());
        }

        // GET api/budget/manage/departments
        [HttpGet("manage/departments")]
        public async Task<IActionResult> GetManageDepartments()
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            return Ok(await _service.GetTigerDepartmentsAsync());
        }

        // GET api/budget/manage/usage?accountCode=74800&mapGlDeptId=12&year=2026
        [HttpGet("manage/usage")]
        public async Task<IActionResult> GetManageUsage([FromQuery] GlMappingUsageParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            return Ok(await _service.GetGlMappingUsageAsync(p));
        }

        [HttpPost("ai/summarize-comment")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SummarizeComment([FromBody] SummarizeCommentRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (req == null || string.IsNullOrWhiteSpace(req.Comment))
            {
                return Ok(new
                {
                    success = false,
                    message = "Please enter a comment first."
                });
            }

            var result = await _commentAiService.SummarizeCommentAsync(
                req.Comment, req.CommentType, HttpContext.RequestAborted
            );

            return Ok(new
            {
                success = result.Success,
                summary = result.Summary,
                message = result.Message
            });
        }

        [HttpPost("save-remark")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRemark([FromBody] SaveRemarkRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            var (success, message) = await _service.SaveRemarkAsync(
                req.ExpenseId,
                req.MapGlDeptId,
                req.Year,
                req.Month,
                req.Remark,
                employeeId
            );

            return Ok(new { success, message });
        }

        [HttpPost("save-frozen-actual")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFrozenActual([FromBody] SaveFrozenActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var (success, message) = await _service.SaveFrozenActualAsync(
                req.ExpenseId,
                req.MapGlDeptId,
                req.Year,
                req.Month,
                req.Actual,
                employeeId);

            return Ok(new { success, message });
        }

        [HttpPost("save-revisions")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRevisions([FromBody] SaveRevisionsRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            var (success, message) = await _service.SaveRevisionsAsync(
                req.RevisionItems,
                employeeId,
                req.BudgetPlans
            );

            return Ok(new { success, message });
        }

        [HttpPost("freeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Freeze([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var (success, message) = await _service.FreezeMonthAsync(
                req.Year,
                req.Month,
                employeeId
            );

            return Ok(new { success, message });
        }

        [HttpPost("unfreeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unfreeze([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var (success, message) = await _service.UnfreezeMonthAsync(
                req.Year,
                req.Month,
                employeeId
            );

            return Ok(new { success, message });
        }
    }
}
