using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/budget")]
    [ApiController]
    public class BudgetControlApiController : BaseController
    {
        private readonly IBudgetControlService _service;
        public BudgetControlApiController(IBudgetControlService service, S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext, IConfiguration config): base(config, tigercontext, s1context)
        {
            _service = service;
        }

        private async Task<(string? deptCode, string? deptName)?> GetPersonDeptAsync(string employeeId)
        {
            var result = await _tigercontext.PNT_Person
                .AsNoTracking()
                .Where(x => x.PersonCode == employeeId && x.ResignStatus == true && x.ChkDeletePerson == true)
                .Join(_tigercontext.PNM_Dept.AsNoTracking(), emp => emp.deptID, dept => dept.deptID, (emp, dept) => new { dept.deptCode, dept.deptName })
                .FirstOrDefaultAsync();

            return result == null ? null : (result.deptCode, result.deptName);
        }

        [HttpGet("expenses-table")]
        public async Task<IActionResult> ExpensesTable([FromQuery] ExpensesTableParams p)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var person = await GetPersonDeptAsync(employeeId);

            var isAccounting = person?.deptCode == "02AF"
                               || person?.deptName == "บัญชีและการเงิน";

            if (!isAccounting)
                p.DeptCode = person?.deptCode ?? string.Empty;

            var result = await _service.GetExpensesTableAsync(p);
            return Ok(result);
        }

        [HttpGet("expenses-plan")]
        public async Task<IActionResult> ExpensesPlan([FromQuery] int year)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var person = await GetPersonDeptAsync(employeeId);

            if (person == null)
            {
                return Ok(new
                {
                    success = false, message = "ไม่พบข้อมูลแผนกของผู้ใช้งาน"
                });
            }

            if (year <= 0)
            {
                year = DateTime.Now.Year;
            }

            var p = new ExpensesPlanParams
            {
                Year = year, DeptCode = person.Value.deptCode, DeptName = person.Value.deptName
            };

            var result = await _service.GetExpensesPlanAsync(p);
            return Ok(result);
        }

        [HttpPost("create-expenses-plan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateExpensesPlanApi([FromBody] CreateExpensesPlan req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) return Unauthorized();

            var person = await GetPersonDeptAsync(employeeId);

            if (person == null || string.IsNullOrWhiteSpace(person.Value.deptCode))
            {
                return Ok(new { success = false, message = "ไม่พบข้อมูลแผนกของผู้ใช้งาน" });
            }


            var result = await _service.CreateExpensesPlanAsync(req, employeeId, person.Value.deptCode!);
            return Ok(new {success = result.success, message = result.message});
        }

        [HttpPost("save-remark")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRemark([FromBody] SaveRemarkRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId)) return Unauthorized();

            var (success, message) = await _service.SaveRemarkAsync(req.ExpenseId, req.Remark, employeeId);
            return Ok(new { success, message});
        }

        [HttpPost("save-revisions")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRevisions([FromBody] SaveRevisionsRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId)) return Unauthorized();

            var (success, message) = await _service.SaveRevisionsAsync(req.Revisions,req.Remarks, employeeId);
            return Ok(new { success, message});
        }

        [HttpPost("freeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Freeze([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId)) return Unauthorized();

            var (success, message) = await _service.FreezeMonthAsync(req.Year, req.Month, employeeId);
            return Ok(new { success, message});
        }

        [HttpPost("unfreeze")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unfreeze([FromBody] FreezeMonthRequest req)
        {
            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
            if (string.IsNullOrWhiteSpace(employeeId)) return Unauthorized();

            var (success, message) = await _service.UnfreezeMonthAsync(req.Year, req.Month, employeeId);
            return Ok(new { success, message});
        }

        //[HttpPost("import-expense-actual")]
        //[ValidateAntiForgeryToken]
        //public async Task<IActionResult> ImportExpenseActual([FromBody] ImportExpenseActualRequest req)
        //{
        //    var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);
        //    if (string.IsNullOrWhiteSpace(employeeId)) return Unauthorized();

        //    if (req.Year <= 0 || req.Month <= 0 || req.Month > 12)
        //    {
        //        return Ok(new{success = false, message = "Invalid year or month."});
        //    }

        //    var result = await _service.ImportExpenseActualAsync(req.Year, req.Month, employeeId);
        //    var success = result.UpdatedRowCount > 0;
        //    var message = result.UpdatedRowCount > 0
        //        ? $"Import completed. {result.UpdatedRowCount} record(s) updated."
        //        : "No records were updated.";
        //    return Ok(new { success, message, result });
        //}
    }
}