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
        [ValidateAntiForgeryToken]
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
        // Feeds the Expense Summary page, which every department reads — the figures here are a
        // company-wide rollup by GL account code, not a per-department view, so no Accounting
        // check guards it. Restricting the page again is a Manage Menu change (put a permission
        // code on its menu item), not a code change.
        [HttpGet("account-codes")]
        public async Task<IActionResult> AccountCodes([FromQuery] int? year, [FromQuery] int? month)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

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

            // Accounting authority sees every department; everyone else is pinned to their own.
            if (!HasPermission(BudgetPermissionCodes.AFAuth))
            {
                var (deptCode, _, _) = await _service.GetPersonDeptCodeAsync(employeeId);
                p.DeptCode = deptCode ?? string.Empty;
            }

            var result = await _service.GetExpensesTableAsync(p);
            return Ok(result);
        }

        // GET api/budget/gl-group-summary?Year=2026&Month=3
        [HttpGet("gl-group-summary")]
        public async Task<IActionResult> GlGroupSummary([FromQuery] GlGroupSummaryParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!HasPermission(BudgetPermissionCodes.AFAuth))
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

            return Ok(await _service.GetPdPlanAsync(p, employeeId,
                HasPermission(BudgetPermissionCodes.PdPlanEditAll)));
        }

        // GET api/budget/history?targetType=pd-week&year=2026&month=6&weekNo=1&budgetItemId=3&budgetItemRowR=300
        [HttpGet("history")]
        public async Task<IActionResult> History([FromQuery] BudgetHistoryParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            return Ok(await _service.GetBudgetHistoryAsync(p, employeeId, HasPermission(BudgetPermissionCodes.AFAuth)));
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

        // ── Manage Mappings ───────────────────────────────────────────────────────
        // GET api/budget/manage/accounts
        [HttpGet("manage/accounts")]
        public async Task<IActionResult> GetManageAccounts()
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!HasPermission(BudgetPermissionCodes.AFAuth))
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

            if (!HasPermission(BudgetPermissionCodes.AFAuth))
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

            if (!HasPermission(BudgetPermissionCodes.AFAuth))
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

    }
}
