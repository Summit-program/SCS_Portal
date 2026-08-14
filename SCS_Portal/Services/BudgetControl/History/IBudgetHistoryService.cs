namespace SCS_Portal.Services.BudgetControl.History
{
    /// <summary>
    /// The revision-history modal, which the Expenses, Expense Plan and PD Plan screens all open
    /// over their own figures.
    /// </summary>
    /// <remarks>
    /// Reads across both aggregates — TrnExpense/TrnExpenseVersion on one side, TrnBudgetMonth/
    /// Week and their versions on the other — so it belongs to neither feature service. It only
    /// ever reads, which is what makes a cross-aggregate reader safe to keep in one place.
    /// </remarks>
    public interface IBudgetHistoryService
    {
        Task<BudgetHistoryResponse> GetBudgetHistoryAsync(BudgetHistoryParams p, string employeeId, bool afAuth);
    }
}
