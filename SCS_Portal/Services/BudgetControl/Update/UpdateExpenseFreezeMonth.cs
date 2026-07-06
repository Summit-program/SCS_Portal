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
                var modifier = await _tigercontext.PNT_Person
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);
                var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employeeId;
                var expensesToFreeze = await _s1context.TrnExpenses
                    .Where(e => e.expense_year == year && e.expense_month == month && e.expense_isactive)
                    .ToListAsync();

                if (expensesToFreeze.Count == 0)
                {
                    return (false, "No active expenses found for this period.");
                }

                foreach (var e in expensesToFreeze)
                {
                    e.expense_isfrozen = true;
                    e.frozen_by = modifierName;
                    e.frozen_date = DateTimeHelper.NowUnspecified;
                    e.expense_actual_freeze = e.expense_actual;
                    e.modified_by = modifierName;
                    e.modified_date = DateTimeHelper.NowUnspecified;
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
