using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool IsAccounting, List<DeptDto> Departments)> GetExpensesPageDataAsync(
            string employeeId)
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

            var isAccounting = !string.IsNullOrWhiteSpace(employeeId) &&
                await IsAccountingUserAsync(employeeId);

            return (isAccounting, departments);
        }
    }
}
