using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl;

namespace SCS_Portal.Controllers
{
    public class BudgetControlController : BaseController
    {
        private readonly IBudgetControlService _budgetControlService;

        public BudgetControlController(ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, IConfiguration config, IBudgetControlService budgetControlService): base(config, tigercontext, s1context) 
        {
            _budgetControlService = budgetControlService; 
        }

        [HttpGet]
        public async Task<IActionResult> Expenses()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employeeId = HttpContext.Session.GetString(Constants.SessionKeys.EmployeeId);

            var personDept = await _tigercontext.PNT_Person
                .AsNoTracking()
                .Where(x => x.PersonCode == employeeId && x.ResignStatus == true && x.ChkDeletePerson == true)
                .Join(_tigercontext.PNM_Dept.AsNoTracking(), emp => emp.deptID, dept => dept.deptID, (emp, dept) => new { dept.deptCode, dept.deptName })
                .FirstOrDefaultAsync();

            var deptCode = personDept?.deptCode ?? "";
            var deptName = personDept?.deptName ?? "";
            ViewData["deptCode"] = personDept?.deptCode ?? "";
            ViewData["dept"] = personDept?.deptName ?? "";
            ViewData["IsAccounting"] = (personDept?.deptCode == "02AF" || personDept?.deptName == "บัญชีและการเงิน");
            ViewData["DeptShortName"] = !string.IsNullOrWhiteSpace(deptCode) && deptCode.Length >= 4 ? deptCode.Substring(2, 2) : deptCode;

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

        [HttpGet]
        public IActionResult ExpensesPlan()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }
    }
}
