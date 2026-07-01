using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Saves (or clears) the comment/remark on an expense row.
        /// Maps to the inline-editable Comment column in the Expenses table.
        /// </summary>
        public async Task<(bool success, string message)> SaveRemarkAsync(
            int    expenseId,
            string? remark,
            string  employeeId)
        {
            try
            {
                var model = await _s1context.TrnExpenses
                    .FirstOrDefaultAsync(e => e.expense_id == expenseId && e.expense_isactive);

                if (model == null)
                    return (false, "Expense record not found.");

                var modifier = await _tigercontext.PNT_Person
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);

                model.expense_remark  = string.IsNullOrWhiteSpace(remark) ? null : remark.Trim();
                model.modified_by     = modifier != null
                    ? $"{modifier.FnameE} {modifier.LnameE}"
                    : employeeId;
                model.modified_date   = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();

                return (true, "Comment saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
