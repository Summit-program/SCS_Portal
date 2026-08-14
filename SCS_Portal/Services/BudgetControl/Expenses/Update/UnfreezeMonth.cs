using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> UnfreezeMonthAsync(int year, int month, string employeeId)
        {
            if (month <= 0 || month > 12)
            {
                return (false, "Invalid month.");
            }

            var now = DateTime.Now;
            var modifier = await _tigercontext.PNT_Person
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PersonCode == employeeId);
            var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}".Trim() : employeeId;
            var rows = await _s1context.TrnExpenses
                .Where(x => x.expense_year == year)
                .Where(x => x.expense_month == month)
                .Where(x => x.expense_isactive)
                .ToListAsync();

            if (rows.Count == 0)
            {
                return (false, "No expense records found.");
            }

            var frozenRows = rows
                .Where(x => x.expense_isfrozen)
                .ToList();

            if (frozenRows.Count == 0)
            {
                return (true, "This month is already unfrozen.");
            }

            foreach (var row in frozenRows)
            {
                row.expense_isfrozen = false;
                row.expense_actual_freeze = null;
                row.frozen_by = null;
                row.frozen_date = null;
                row.modified_by = modifierName;
                row.modified_date = now;
            }

            await _s1context.SaveChangesAsync();

            return (true, $"Unfrozen {frozenRows.Count} expense rows.");
        }
    }
}
