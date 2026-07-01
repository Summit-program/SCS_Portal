using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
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
    }
}
