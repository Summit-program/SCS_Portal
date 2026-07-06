using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<ExpenseActualImportResponseModel> ImportExpenseActualAsync(int year, int month, string employeeId)
        {
            if (year <= 0 || month <= 0 || month > 12)
            {
                return new ExpenseActualImportResponseModel
                {
                 Year = year, Month = month, Messages = { "Invalid year or month."}
                };
            }

            var now = DateTime.Now;

            var previewRows = await PreviewExpenseActualAsync(year, month);

            var mappedRows = previewRows
                .Where(x => x.IsMapped)
                .Where(x => x.MapGlDeptId.HasValue)
                .ToList();

            var actualByMapGlDept = mappedRows
                .GroupBy(x => x.MapGlDeptId!.Value)
                .Select(g => new
                {
                    MapGlDeptId = g.Key, ActualAmount = g.Sum(x => x.ActualAmount)
                })
                .ToList();

            var mapGlDeptIds = actualByMapGlDept
                .Select(x => x.MapGlDeptId)
                .ToList();

            var expenses = await _s1context.TrnExpenses
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == year)
                .Where(x => x.expense_month == month)
                .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id))
                .ToListAsync();

            var expenseDict = expenses
                .GroupBy(x => x.map_gl_dept_id)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.expense_id)
                        .First()
                );

            var response = new ExpenseActualImportResponseModel
            {
                Year = year, Month = month, PreviewRowCount = previewRows.Count, MappedRowCount = mappedRows.Count
            };

            foreach (var item in actualByMapGlDept)
            {
                if (!expenseDict.TryGetValue(item.MapGlDeptId, out var expense))
                {
                    response.SkippedNotFoundCount++;
                    response.Messages.Add($"MapGlDeptId {item.MapGlDeptId}: TrnExpense not found.");
                    continue;
                }

                if (expense.expense_isfrozen)
                {
                    response.SkippedFrozenCount++;
                    response.Messages.Add($"ExpenseId {expense.expense_id}: skipped because frozen.");
                    continue;
                }

                expense.expense_actual = item.ActualAmount;
                expense.modified_by = employeeId;
                expense.modified_date = now;

                response.UpdatedRowCount++;
                response.Messages.Add($"ExpenseId {expense.expense_id}: actual updated to {item.ActualAmount:N2}.");
            }

            await _s1context.SaveChangesAsync();

            return response;
        }
    }
}