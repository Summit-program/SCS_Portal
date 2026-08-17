using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> FreezeMonthAsync(int year, int month, string employeeId)
        {
            try
            {
                // 1. Find all active expenses for this year/month
                var expensesToFreeze = await _s1context.TrnExpenses
                    .Where(e => e.expense_year == year
                             && e.expense_month == month
                             && e.expense_isactive)
                    .ToListAsync();

                if (expensesToFreeze.Count == 0)
                {
                    return (false, "No active expenses found for this period.");
                }

                // Completeness gate: freezing locks this month's Budget/Actual for every
                // department, so a department that never got either entered would be locked at
                // zero permanently. Every active department needs at least one non-zero row.
                var emptyDepartments = await GetDeptsWithZeroExpenseAsync(expensesToFreeze);
                if (emptyDepartments.Count > 0)
                {
                    return (false,
                        $"Cannot freeze: the following department(s) have no Budget or Actual for this period: " +
                        $"{string.Join(", ", emptyDepartments)}.");
                }

                var unfrozenExpenses = expensesToFreeze
                    .Where(e => !e.expense_isfrozen)
                    .ToList();

                if (unfrozenExpenses.Count == 0)
                {
                    return (true, "This month is already frozen.");
                }

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var frozenDate = DateTimeHelper.NowUnspecified;

                foreach (var e in unfrozenExpenses)
                {
                    e.expense_isfrozen = true;
                    e.frozen_by = modifierName;
                    e.frozen_date = frozenDate;
                    
                    // Snapshot the actuals so they don't change if Odoo numbers change later
                    e.expense_actual_freeze = e.expense_actual;

                    e.modified_by = modifierName;
                    e.modified_date = frozenDate;
                }

                await _s1context.SaveChangesAsync();

                return (true, "Month frozen successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // Active department = one with at least one active MasMapGlDept row — same set
        // Expenses()/GetExpensesPlanAsync scope their department list to. A department with no
        // TrnExpenses rows at all for the month counts as zero, same as one whose rows sum to
        // zero — expensesToFreeze is already loaded for this period, so this reuses it rather
        // than re-querying TrnExpenses.
        private async Task<List<string>> GetDeptsWithZeroExpenseAsync(List<TrnExpenseModel> expensesForPeriod)
        {
            var deptCodeByMapId = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(m => !string.IsNullOrWhiteSpace(m.dept_cmb2code))
                .ToDictionaryAsync(m => m.map_gl_dept_id, m => m.dept_cmb2code!);

            var activeDeptCodes = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(m => m.map_gl_dept_isactive && !string.IsNullOrWhiteSpace(m.dept_cmb2code))
                .Select(m => m.dept_cmb2code!)
                .Distinct()
                .ToListAsync();

            var totalByDept = expensesForPeriod
                .Where(e => deptCodeByMapId.ContainsKey(e.map_gl_dept_id))
                .GroupBy(e => deptCodeByMapId[e.map_gl_dept_id], StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(e => e.expense_plan + e.expense_actual), StringComparer.OrdinalIgnoreCase);

            return activeDeptCodes
                .Where(code => !totalByDept.TryGetValue(code, out var total) || total == 0)
                .OrderBy(c => c)
                .ToList();
        }
    }
}
