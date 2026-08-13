using SCS_Portal.Services.BudgetControl.Shared;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        // Departments only — whether the caller has Accounting authority is a permission
        // question the controller answers with HasPermission(BudgetPermissionCodes.AFAuth).
        public async Task<List<DeptDto>> GetExpensesPageDataAsync()
        {
            var mappedDeptCodes = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(x => x.map_gl_dept_isactive)
                .Select(x => x.dept_cmb2code)
                .Distinct()
                .ToListAsync();

            var departments = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(x => mappedDeptCodes.Contains(x.deptCode))
                .OrderBy(x => x.deptCode)
                .Select(x => new DeptDto
                {
                    DeptCode = x.deptCode ?? string.Empty,
                    DeptName = x.deptName ?? string.Empty
                })
                .ToListAsync();

            return departments;
        }
    }
}
