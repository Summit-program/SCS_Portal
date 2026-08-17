using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class ImportExpenseActualRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }

    public class ExpenseActualImportResponseModel
    {
        public bool Success { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int PreviewRowCount { get; set; }
        public int MappedRowCount { get; set; }
        public int UpdatedRowCount { get; set; }
        public int SkippedFrozenCount { get; set; }
        public int SkippedNotFoundCount { get; set; }
        public List<string> Messages { get; set; } = new();
    }

    public partial class ExpensesService
    {
        public async Task<ExpenseActualImportResponseModel> ImportExpenseActualAsync(int year, int month, string employeeId)
        {
            if (year <= 0 || month <= 0 || month > 12)
            {
                return new ExpenseActualImportResponseModel
                {
                    Year = year,
                    Month = month,
                    Messages = { "Invalid year or month." }
                };
            }

            if (await IsExpenseMonthFrozenAsync(year, month))
            {
                return new ExpenseActualImportResponseModel
                {
                    Year = year,
                    Month = month,
                    Messages = { "This month is frozen. Unfreeze it before syncing Actual." }
                };
            }

            var previewRows = await PreviewExpenseActualAsync(year, month);

            var mappedRows = previewRows
                .Where(x => x.IsMapped)
                .Where(x => x.MapGlDeptId.HasValue)
                .ToList();

            var actualByMapGlDept = mappedRows
                .GroupBy(x => x.MapGlDeptId!.Value)
                .Select(g => new
                {
                    MapGlDeptId = g.Key,
                    ActualAmount = g.Sum(x => x.ActualAmount)
                })
                .ToList();

            var expenses = await _s1context.TrnExpenses
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == year)
                .Where(x => x.expense_month == month)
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
                Year = year,
                Month = month,
                PreviewRowCount = previewRows.Count,
                MappedRowCount = mappedRows.Count
            };

            // ── Diagnostics ────────────────────────────────────────────────
            // Surface exactly why Actual stayed 0: distinguishes an empty Odoo
            // period (previewRows == 0) from Odoo returning rows that no GL
            // mapping matched (previewRows > 0 but mapped == 0), and lists the
            // unmapped reasons so a bad dept/account key is visible on the page.
            var unmappedRows = previewRows
                .Where(x => !x.IsMapped)
                .ToList();

            response.Messages.Add(
                $"[DIAG] preview={previewRows.Count}, mapped={mappedRows.Count}, unmapped={unmappedRows.Count}, distinctMapGlDept={actualByMapGlDept.Count}.");

            if (previewRows.Count == 0)
            {
                response.Messages.Add("[DIAG] Odoo returned no rows for this period (both account.analytic.line and account.move.line empty).");
            }

            foreach (var grp in unmappedRows
                .GroupBy(x => x.MapMessage ?? "(no reason)")
                .OrderByDescending(g => g.Count()))
            {
                var sample = grp.First();
                response.Messages.Add(
                    $"[UNMAPPED x{grp.Count()}] {grp.Key} — e.g. account {sample.AccountCode}, dept \"{sample.SourceDeptName}\" (short: {sample.DeptShortName ?? "?"}), amount {sample.ActualAmount:N2}.");
            }

            // Abort before touching TrnExpenses at all — the zero-out loop below keys off
            // mappedRows (via actualByMapGlDept), not previewRows, so this is the real trigger for
            // "everything gets wiped": the 14 fixed MoveLineOnlyAccountConfig accounts always add a
            // row regardless of whether their Odoo query found anything, so previewRows can be
            // non-zero while every row is still wrongly unmapped/zeroed if resolution silently
            // failed upstream. Odoo failures now throw (see GetExpenseActualPreview.cs) and get
            // caught by the controller as success:false, but a genuinely empty/unmapped period —
            // not an exception, just nothing matched — still needs this guard so it isn't
            // indistinguishable from "confirmed zero everywhere."
            if (mappedRows.Count == 0)
            {
                response.Success = false;
                response.Messages.Add(
                    "Sync aborted: Odoo returned no usable/mapped data for this period. Existing Actual values were preserved — no changes were made.");
                return response;
            }

            var importedMapGlDeptIds = actualByMapGlDept
                .Select(x => x.MapGlDeptId)
                .ToHashSet();

            // Resolved once, above both loops — the person code is the same for every row.
            var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

            foreach (var expense in expenses)
            {
                if (expense.expense_isfrozen) continue;
                if (importedMapGlDeptIds.Contains(expense.map_gl_dept_id)) continue;

                expense.expense_actual = 0;
                expense.modified_by = modifierName;
                expense.modified_date = DateTimeHelper.NowUnspecified;

                response.Messages.Add($"ExpenseId {expense.expense_id}: actual reset to 0 because no Odoo row was returned.");
            }

            foreach (var item in actualByMapGlDept)
            {
                if (!expenseDict.TryGetValue(item.MapGlDeptId, out var expense))
                {
                    expense = new TrnExpenseModel
                    {
                        expense_year = year,
                        expense_month = month,
                        map_gl_dept_id = item.MapGlDeptId,
                        expense_plan = 0,
                        expense_actual = 0,
                        expense_actual_freeze = null,
                        expense_isfrozen = false,
                        expense_isactive = true,
                        expense_remark = null,
                        created_by = modifierName,
                        created_date = DateTimeHelper.NowUnspecified,
                        modified_by = modifierName,
                        modified_date = DateTimeHelper.NowUnspecified
                    };
                    _s1context.TrnExpenses.Add(expense);
                    expenseDict[item.MapGlDeptId] = expense;

                    response.Messages.Add($"MapGlDeptId {item.MapGlDeptId}: TrnExpense created because actual exists without plan.");
                }

                if (expense.expense_isfrozen)
                {
                response.SkippedFrozenCount++;
                response.Messages.Add($"ExpenseId {expense.expense_id}: skipped because frozen.");
                continue;
                }

                expense.expense_actual = item.ActualAmount;
                expense.modified_by = modifierName;
                expense.modified_date = DateTimeHelper.NowUnspecified;

                response.UpdatedRowCount++;
                response.Messages.Add($"ExpenseId {expense.expense_id}: actual updated to {item.ActualAmount:N2}.");
            }

            await _s1context.SaveChangesAsync();

            response.Success = true;
            return response;
        }
    }
}
