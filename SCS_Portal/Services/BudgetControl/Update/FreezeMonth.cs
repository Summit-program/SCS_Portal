using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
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
    }
}
