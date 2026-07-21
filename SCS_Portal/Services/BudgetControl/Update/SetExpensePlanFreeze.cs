using System.Data;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> SetExpensePlanFreezeAsync(
            int year,
            bool isPlanFrozen,
            string employeeId)
        {
            if (year <= 0)
            {
                return (false, "Invalid Budget Year.");
            }

            if (!await IsAccountingUserAsync(employeeId))
            {
                return (false, "Only Accounting can freeze or unfreeze the Annual Plan.");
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
                        Year = year
                    };

                    _s1context.MasExpensePlanFreeze.Add(planFreeze);
                }

                planFreeze.IsPlanFrozen = isPlanFrozen;
                planFreeze.FrozenBy = isPlanFrozen ? modifierName : null;
                planFreeze.FrozenDate = isPlanFrozen ? now : null;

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
    }
}
