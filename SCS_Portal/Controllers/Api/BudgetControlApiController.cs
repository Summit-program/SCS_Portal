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

        public BudgetControlApiController(
            IBudgetControlService service,
            IGlAccountService glAccountService,
            IConfiguration config,
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context)
            : base(config, tigercontext, s1context)
        {
            _service = service;
            _glAccountService = glAccountService;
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

            var (deptCode, deptName) = await _service.GetPersonDeptCodeAsync(employeeId);
            var isAccounting = (deptCode != null && deptCode.Contains("AF"))
                            || deptName == "บัญชีและการเงิน";

            if (!isAccounting)
                p.DeptCode = deptCode ?? string.Empty;

            var result = await _service.GetExpensesTableAsync(p);
            return Ok(result);
        }

        // ── Expense Plan (annual plan grid — scoped to the user's own dept) ───────
        // GET api/budget/expenses-plan?year=2026
        [HttpGet("expenses-plan")]
        public async Task<IActionResult> ExpensesPlan([FromQuery] int? year)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var (deptCode, deptName) = await _service.GetPersonDeptCodeAsync(employeeId);

            var p = new ExpensesPlanParams
            {
                Year = year ?? DateTime.Now.Year,
                DeptCode = deptCode ?? string.Empty,
                DeptName = deptName ?? string.Empty
            };

            return Ok(await _service.GetExpensesPlanAsync(p));
        }

        // POST api/budget/create-expenses-plan
        [HttpPost("create-expenses-plan")]
        public async Task<IActionResult> CreateExpensesPlan([FromBody] CreateExpensesPlan request)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var (deptCode, _) = await _service.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(deptCode))
                return Ok(new { success = false, message = "ไม่พบแผนกของผู้ใช้งาน" });

            var (success, message) = await _service.CreateExpensesPlanAsync(request, employeeId, deptCode);
            return Ok(new { success, message });
        }

        // ── Sale & PD Plan (budget-vs-actual worksheet — MOCK data source) ────────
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

            return Ok(await _service.GetPdPlanAsync(p));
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

            var result = await _service.ImportExpenseActualAsync(req.Year, req.Month, employeeId);
            return Ok(new { success = true, result });
        }

        // POST api/budget/expense-actual-preview
        [HttpPost("expense-actual-preview")]
        public async Task<IActionResult> ExpenseActualPreview([FromBody] ImportExpenseActualRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            if (!await _service.IsAccountingUserAsync(employeeId))
                return Forbid();

            var rows = await _service.PreviewExpenseActualAsync(req.Year, req.Month);
            return Ok(new { success = true, year = req.Year, month = req.Month, rows });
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
    }
}
