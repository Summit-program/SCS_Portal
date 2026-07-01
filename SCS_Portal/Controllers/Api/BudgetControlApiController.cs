using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/budget")]
    [ApiController]
    public class BudgetControlApiController : ControllerBase
    {
        private readonly IBudgetControlService _service;
        private readonly IGlAccountService _glAccountService;
        private readonly ApplicationDBContext _tigercontext;

        public BudgetControlApiController(
            IBudgetControlService service,
            IGlAccountService glAccountService,
            ApplicationDBContext tigercontext)
        {
            _service = service;
            _glAccountService = glAccountService;
            _tigercontext = tigercontext;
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

            if (!IsAccountingUser(employeeId))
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

            var person = _tigercontext.PNT_Person
                .Where(x => x.PersonCode == employeeId && x.ResignStatus == true && x.ChkDeletePerson == true)
                .Join(_tigercontext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new { dept.deptCode, dept.deptName })
                .FirstOrDefault();

            var isAccounting = (person?.deptCode != null && person.deptCode.StartsWith("02AF"))
                            || person?.deptName == "บัญชีและการเงิน";

            if (!isAccounting)
                p.DeptCode = person?.deptCode ?? string.Empty;

            var result = await _service.GetExpensesTableAsync(p);
            return Ok(result);
        }

        // POST api/budget/save-remark
        [HttpPost("save-remark")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRemark([FromBody] SaveRemarkRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _service.SaveRemarkAsync(req.ExpenseId, req.Remark, employeeId);
            return Ok(new { success, message });
        }

        // POST api/budget/save-revisions
        [HttpPost("save-revisions")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRevisions([FromBody] SaveRevisionsRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _service.SaveRevisionsAsync(req.Revisions, employeeId);
            return Ok(new { success, message });
        }

        // POST api/budget/freeze
        [HttpPost("freeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Freeze([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            var (success, message) = await _service.FreezeMonthAsync(req.Year, req.Month, employeeId);
            return Ok(new { success, message });
        }

        // ── Manage Mappings ───────────────────────────────────────────────────────
        // GET api/budget/manage/accounts
        [HttpGet("manage/accounts")]
        public async Task<IActionResult> GetManageAccounts()
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Unauthorized();

            if (!IsAccountingUser(employeeId))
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

            if (!IsAccountingUser(employeeId))
                return Forbid();

            return Ok(await _service.GetTigerDepartmentsAsync());
        }

        // POST api/budget/manage/toggle-active
        [HttpPost("manage/toggle-active")]
        public async Task<IActionResult> ToggleActive([FromBody] ToggleActiveRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            if (!IsAccountingUser(employeeId))
                return Ok(new { success = false, message = "Access denied." });

            var (success, message) = await _service.ToggleAccountCodeActiveAsync(req.AccountCode, req.IsActive, employeeId);
            return Ok(new { success, message });
        }

        // POST api/budget/manage/create
        [HttpPost("manage/create")]
        public async Task<IActionResult> CreateMapping([FromBody] ManageMappingRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            if (!IsAccountingUser(employeeId))
                return Ok(new { success = false, message = "Access denied." });

            var (success, message) = await _service.CreateGlDeptMappingAsync(req.AccountCode, req.DeptCmb2Code, req.IsActive, employeeId);
            return Ok(new { success, message });
        }

        // POST api/budget/manage/update
        [HttpPost("manage/update")]
        public async Task<IActionResult> UpdateMapping([FromBody] ManageMappingRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            if (!IsAccountingUser(employeeId))
                return Ok(new { success = false, message = "Access denied." });

            if (!req.MapGlDeptId.HasValue)
                return Ok(new { success = false, message = "Mapping ID is required." });

            var (success, message) = await _service.UpdateGlDeptMappingAsync(req.MapGlDeptId.Value, req.AccountCode, req.DeptCmb2Code, req.IsActive, employeeId);
            return Ok(new { success, message });
        }

        // POST api/budget/manage/delete
        [HttpPost("manage/delete")]
        public async Task<IActionResult> DeleteMapping([FromBody] DeleteMappingRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId))
                return Ok(new { success = false, message = "Session expired. Please log in again." });

            if (!IsAccountingUser(employeeId))
                return Ok(new { success = false, message = "Access denied." });

            var (success, message) = await _service.DeleteGlDeptMappingAsync(req.MapGlDeptId, employeeId);
            return Ok(new { success, message });
        }

        private bool IsAccountingUser(string employeeId)
        {
            var person = _tigercontext.PNT_Person
                .Where(x => x.PersonCode == employeeId && x.ResignStatus == true && x.ChkDeletePerson == true)
                .Join(_tigercontext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new { dept.deptCode, dept.deptName })
                .FirstOrDefault();

            return (person?.deptCode != null && person.deptCode.StartsWith("02AF"))
                || person?.deptName == "บัญชีและการเงิน";
        }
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
