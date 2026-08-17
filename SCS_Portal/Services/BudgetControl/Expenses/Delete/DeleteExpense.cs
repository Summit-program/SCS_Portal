namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> DeleteExpenseAsync(int expense_id, string employee_id)
        {
            try
            {
                var model = await _s1context.TrnExpenses.FindAsync(expense_id);
                if (model == null) return (false, "Expense not found.");

                _s1context.TrnExpenses.Remove(model);
                await _s1context.SaveChangesAsync();

                return (true, "Expense deleted successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
