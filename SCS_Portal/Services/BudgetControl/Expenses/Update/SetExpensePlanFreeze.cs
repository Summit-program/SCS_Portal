using System.Data;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class ExpensePlanFreezeRequest
    {
        public int Year { get; set; }
        public bool IsPlanFrozen { get; set; }
    }

    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> SetExpensePlanFreezeAsync(
            int year,
            bool isPlanFrozen,
            string employeeId,
            bool afAuth)
        {
            if (year <= 0)
            {
                return (false, "Invalid Budget Year.");
            }

            if (!afAuth)
            {
                return (false, "Only Accounting can freeze or unfreeze the Annual Plan.");
            }

            // Completeness gate: freezing locks every department's Budget for the year, so a
            // department that never got a plan entered would be locked at zero permanently.
            // Only checked when turning freeze ON — unfreezing always needs to go through.
            if (isPlanFrozen)
            {
                var emptyDepartments = await GetDeptsWithZeroExpensePlanAsync(year);
                if (emptyDepartments.Count > 0)
                {
                    return (false,
                        $"Cannot freeze: the following departments have no Budget entered for {year}: " +
                        $"{string.Join(", ", emptyDepartments)}.");
                }
            }

            await using var transaction = await _s1context.Database
                .BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                var planFreeze = await _s1context.MasExpensePlanFreeze
                    .SingleOrDefaultAsync(x => x.Year == year);

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                if (planFreeze == null)
                {
                    planFreeze = new MasExpensePlanFreezeModel
                    {
                        Year = year,
                        created_by = await _employeeLookup.GetEmployeeNameAsync(employeeId),
                        created_date = DateTimeHelper.NowUnspecified
                    };

                    _s1context.MasExpensePlanFreeze.Add(planFreeze);
                }

                planFreeze.IsPlanFrozen = isPlanFrozen;
                planFreeze.FrozenBy = isPlanFrozen ? modifierName : null;
                planFreeze.FrozenDate = isPlanFrozen ? now : null;
                planFreeze.modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                planFreeze.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

                return isPlanFrozen
                    ? (true, $"Annual Plan for {year} frozen successfully.")
                    : (true, $"Annual Plan for {year} unfrozen successfully.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // Active department = one with at least one active MasMapGlDept row — the same set
        // Expenses()/GetExpensesPlanAsync scope their department list to. A department with no
        // TrnExpenses rows at all for the year counts as zero, same as one whose rows sum to zero.
        private async Task<List<string>> GetDeptsWithZeroExpensePlanAsync(int year)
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

            var planByDept = (await _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(e => e.expense_isactive && e.expense_year == year)
                    .Select(e => new { e.map_gl_dept_id, e.expense_plan })
                    .ToListAsync())
                .Where(e => deptCodeByMapId.ContainsKey(e.map_gl_dept_id))
                .GroupBy(e => deptCodeByMapId[e.map_gl_dept_id], StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(e => e.expense_plan), StringComparer.OrdinalIgnoreCase);

            return activeDeptCodes
                .Where(code => !planByDept.TryGetValue(code, out var total) || total == 0)
                .Select(ToDepartmentShortName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();
        }

        private static string ToDepartmentShortName(string departmentCode)
        {
            var code = departmentCode.Trim();
            var shortNameStart = 0;
            while (shortNameStart < code.Length && char.IsDigit(code[shortNameStart]))
            {
                shortNameStart++;
            }

            var shortName = code[shortNameStart..].TrimStart(' ', '-', '_');

            return string.IsNullOrWhiteSpace(shortName) ? code : shortName;
        }
    }
}
