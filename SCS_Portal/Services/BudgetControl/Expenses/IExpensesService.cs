using SCS_Portal.Services.BudgetControl.Shared;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    /// <summary>
    /// Departmental expenses — the Expense Plan, Expense Revision and Expense Summary screens.
    /// Owns TrnExpense, TrnExpenseVersion and MasExpensePlanFreeze.
    /// </summary>
    /// <remarks>
    /// The annual plan grid and the monthly revision grid are one service, not two, because they
    /// are two screens over one aggregate: the plan grid writes the same TrnExpense rows the
    /// revision grid revises, and the revision grid refuses to save while the plan year is
    /// frozen. Splitting them would put two writers on one table and make the two call each
    /// other in both directions.
    /// </remarks>
    public interface IExpensesService
    {
        // ── Expenses CRUD ─────────────────────────────────────────────────────
        Task<(bool success, string message)> CreateExpenseAsync(TrnExpensesRequest request, string employee_id);
        Task<(bool success, string message)> UpdateExpenseAsync(TrnExpensesRequest request, string employee_id);
        Task<(bool success, string message)> DeleteExpenseAsync(int expense_id, string employee_id);

        // ── Expenses Table (report view) ──────────────────────────────────────
        Task<List<DeptDto>> GetExpensesPageDataAsync();
        Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p);
        Task<(byte[] bytes, string fileName)> ExportExpensesAsync(ExpensesExportParams p);

        // ── Rolled up by GL ───────────────────────────────────────────────────
        Task<ExpensesTableResponse> GetAccountCodesTableAsync(int year, int month);
        Task<GlMappingUsageResponse> GetGlMappingUsageAsync(GlMappingUsageParams p);
        Task<GlGroupSummaryResponse> GetGlGroupSummaryAsync(GlGroupSummaryParams p);

        /// <summary>
        /// The same GL group summary, derived from an expenses table the caller already loaded.
        /// Public so PD Plan can reuse the table it fetched for its GL Code mapping instead of
        /// making this service query it a second time.
        /// </summary>
        Task<GlGroupSummaryResponse> GetGlGroupSummaryFromExpensesAsync(int year, int month, ExpensesTableResponse table);

        // ── Inline Comment ────────────────────────────────────────────────────
        Task<(bool success, string message)> SaveRemarkAsync(int expenseId, int mapGlDeptId, int year, int month, string? remark, string employeeId, bool afAuth);
        Task<(bool success, string message)> SaveFrozenActualAsync(int expenseId, int mapGlDeptId, int year, int month, decimal actual, string employeeId, bool afAuth);

        // ── Revisions & Freezing ──────────────────────────────────────────────
        Task<(bool success, string message)> SaveRevisionsAsync(List<RevisionSaveItem> revisionItems, string employeeId, bool afAuth, Dictionary<int, decimal>? budgetPlans = null);

        Task<(bool success, string message)> FreezeMonthAsync(int year, int month, string employeeId);
        Task<(bool success, string message)> UnfreezeMonthAsync(int year, int month, string employeeId);
        Task<bool> IsExpenseMonthFrozenAsync(int year, int month);

        // ── Expense Plan (annual plan grid) ───────────────────────────────────
        Task<ExpensesPlanResponse> GetExpensesPlanAsync(ExpensesPlanParams p);
        Task<(bool success, string message)> CreateExpensesPlanAsync(CreateExpensesPlan request, string employeeId);
        Task<bool> IsExpensePlanFrozenAsync(int year);
        Task<(bool success, string message)> SetExpensePlanFreezeAsync(int year, bool isPlanFrozen, string employeeId, bool afAuth);

        // ── Expense Actual (import from Odoo analytic lines) ──────────────────
        Task<List<ExpenseActualPreviewRow>> PreviewExpenseActualAsync(int year, int month);
        Task<ExpenseActualImportResponseModel> ImportExpenseActualAsync(int year, int month, string employeeId);

        // ── Expense Plan import (department workbook) ─────────────────────────
        Task<(bool success, ExpensePlanImportPreview? preview, string message)> PreviewExpensePlanImportAsync(IFormFile file, int year, string employeeId, List<int>? months);
        Task<(bool success, string message)> ConfirmExpensePlanImportAsync(IFormFile file, int year, string employeeId, List<ExpensePlanImportCommentInput>? comments, List<int>? months);
    }
}
