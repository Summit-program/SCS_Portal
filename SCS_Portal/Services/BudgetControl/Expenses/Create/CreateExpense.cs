using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    /// <summary>One expense row as the Create and Update operations accept it.</summary>
    public class TrnExpensesRequest
    {
        public int      expense_id          { get; set; }
        public int      expense_year        { get; set; }
        public int      expense_month       { get; set; }
        public int      map_gl_dept_id      { get; set; }
        public decimal  expense_plan        { get; set; }
        public decimal  expense_actual      { get; set; }
        public string?  expense_remark      { get; set; }
        public bool     expense_isactive    { get; set; } = true;
    }

    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> CreateExpenseAsync(TrnExpensesRequest request, string employee_id)
        {
            try
            {
                var creatorName = await _employeeLookup.GetEmployeeNameAsync(employee_id);

                var model = new TrnExpenseModel
                {
                    expense_year       = request.expense_year,
                    expense_month      = request.expense_month,
                    map_gl_dept_id     = request.map_gl_dept_id,
                    expense_plan       = request.expense_plan,
                    expense_actual     = request.expense_actual,
                    expense_remark     = string.IsNullOrWhiteSpace(request.expense_remark) ? null : request.expense_remark.Trim(),
                    expense_isfrozen   = false,
                    expense_isactive   = true,
                    created_by         = creatorName,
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
