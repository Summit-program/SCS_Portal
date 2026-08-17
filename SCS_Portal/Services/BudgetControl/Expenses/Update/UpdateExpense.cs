using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> UpdateExpenseAsync(TrnExpensesRequest request, string employee_id)
        {
            try
            {
                var model = await _s1context.TrnExpenses
                    .FirstOrDefaultAsync(e => e.expense_id == request.expense_id);

                if (model == null)
                    return (false, "Expense not found.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employee_id);

                model.expense_year    = request.expense_year;
                model.expense_month   = request.expense_month;
                model.map_gl_dept_id  = request.map_gl_dept_id;
                model.expense_plan    = request.expense_plan;
                model.expense_actual  = request.expense_actual;
                model.expense_remark  = string.IsNullOrWhiteSpace(request.expense_remark) ? null : request.expense_remark.Trim();
                model.expense_isactive = request.expense_isactive;
                model.modified_by     = modifierName;
                model.modified_date   = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();

                return (true, "Expense updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
