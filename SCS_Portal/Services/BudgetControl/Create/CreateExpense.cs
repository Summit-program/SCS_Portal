using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> CreateExpenseAsync(TrnExpensesRequest request, string employee_id)
        {
            try
            {
                var creator = await _tigercontext.PNT_Person
                    .FirstOrDefaultAsync(p => p.PersonCode == employee_id);

                var model = new TrnExpensesModel
                {
                    expense_year       = request.expense_year,
                    expense_month      = request.expense_month,
                    map_gl_dept_id     = request.map_gl_dept_id,
                    expense_plan       = request.expense_plan,
                    expense_actual     = request.expense_actual,
                    expense_remark     = string.IsNullOrWhiteSpace(request.expense_remark) ? null : request.expense_remark.Trim(),
                    expense_isfrozen   = false,
                    expense_isactive   = true,
                    created_by         = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id,
                    created_date       = DateTimeHelper.NowUnspecified,
                    modified_by        = null,
                    modified_date      = null,
                };

                _s1context.TrnExpenses.Add(model);
                await _s1context.SaveChangesAsync();

                return (true, "Expense created successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
