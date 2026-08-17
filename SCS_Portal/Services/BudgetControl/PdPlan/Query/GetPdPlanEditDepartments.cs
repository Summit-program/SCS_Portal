using Microsoft.EntityFrameworkCore;
using SCS_Portal.Helpers;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public partial class PdPlanService
    {
        public async Task<List<DeptDto>> GetPdPlanEditDepartmentsAsync()
        {
            var rows = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(d => d.deptCode != null && d.deptCode != "")
                .Select(d => new { d.deptCode, d.deptName })
                .ToListAsync();

            return rows
                .Select(d => new DeptDto
                {
                    DeptCode = DeptCodeHelper.Strip(d.deptCode),
                    DeptName = d.deptName ?? d.deptCode!
                })
                .Where(d => d.DeptCode.Length > 0)
                .GroupBy(d => d.DeptCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(d => d.DeptCode)
                .ToList();
        }
    }
}
