using SCS_Portal.Models.BudgetControl;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl
{
    public interface IBudgetControlService
    {
        Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p);

        Task<ExpensesPlanResponse> GetExpensesPlanAsync(ExpensesPlanParams p);

        Task<(bool success, string message)> CreateExpensesPlanAsync(CreateExpensesPlan request, string employeeId, string loginDeptCode);

        Task<(bool success, string message)> SaveRemarkAsync(int expenseId, string? remark, string employeeId);

        Task<(bool success, string message)> SaveRevisionsAsync(Dictionary<int, decimal> revisions, Dictionary<int, string?> remarks, string employeeId);

        Task<(bool success, string message)> FreezeMonthAsync(int year, int month, string employeeId);

        Task<(bool success, string message)> UnfreezeMonthAsync(int year, int month, string employeeId);

        Task<List<ExpenseActualPreviewRow>> PreviewExpenseActualAsync(int year, int month);

        Task<ExpenseActualImportResponseModel> ImportExpenseActualAsync(int year, int month, string employeeId);
    }
}