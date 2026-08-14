using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        public async Task<bool> IsExpensePlanFrozenAsync(int year)
        {
            if (year <= 0)
            {
                return false;
            }

            return await _s1context.MasExpensePlanFreeze
                .AsNoTracking()
                .Where(x => x.Year == year)
                .Select(x => x.IsPlanFrozen)
                .FirstOrDefaultAsync();
        }
    }
}
