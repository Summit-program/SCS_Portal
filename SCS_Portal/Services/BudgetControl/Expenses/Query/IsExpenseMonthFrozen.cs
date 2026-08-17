using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        public async Task<bool> IsExpenseMonthFrozenAsync(int year, int month)
        {
            if (year <= 0 || month < 1 || month > 12)
            {
                return false;
            }

            var monthQuery = _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == year)
                .Where(x => x.expense_month == month);

            var hasMonthRows = await monthQuery.AnyAsync();

            return hasMonthRows &&
                !await monthQuery.AnyAsync(x => !x.expense_isfrozen);
        }
    }
}
