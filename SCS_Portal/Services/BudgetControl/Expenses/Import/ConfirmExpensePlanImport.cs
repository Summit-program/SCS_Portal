using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class ExpensePlanImportCommentInput
    {
        public string AccountCode { get; set; } = string.Empty;
        public int Month { get; set; }
        public string? BudgetRemark { get; set; }
        public string? BudgetRevRemark { get; set; }
    }

    public partial class ExpensesService
    {
        /// <summary>
        /// Re-reads the approved workbook and applies its changed Plan, Revision, and web comment
        /// values. Re-reading prevents a client from modifying the preview payload before save.
        /// </summary>
        public async Task<(bool success, string message)> ConfirmExpensePlanImportAsync(
            IFormFile file, int year, string employeeId,
            List<ExpensePlanImportCommentInput>? comments, List<int>? months)
        {
            var (previewOk, preview, previewMessage) = await PreviewExpensePlanImportAsync(file, year, employeeId, months);
            if (!previewOk || preview == null)
                return (false, previewMessage);

            if (await IsExpensePlanFrozenAsync(year))
                return (false, "The Annual Plan is frozen for this Budget Year. Please use Revision.");

            if (preview.Rows.Count == 0)
                return (true, "No changes found. Nothing was imported.");

            comments ??= new List<ExpensePlanImportCommentInput>();
            if (comments.Any(x => x.Month < 1 || x.Month > 12 || string.IsNullOrWhiteSpace(x.AccountCode)))
                return (false, "One or more import comments have an invalid GL code or month.");
            if (comments.Any(x => (x.BudgetRemark?.Length ?? 0) > 255 || (x.BudgetRevRemark?.Length ?? 0) > 255))
                return (false, "Import comments cannot exceed 255 characters.");

            var commentByKey = comments
                .GroupBy(x => BuildExpensePlanImportCommentKey(x.AccountCode, x.Month), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.Last(), StringComparer.OrdinalIgnoreCase);
            if (commentByKey.Count != comments.Count)
                return (false, "The import contains the same GL/month comment more than once.");

            var previewRowsByKey = preview.Rows.ToDictionary(
                x => BuildExpensePlanImportCommentKey(x.AccountCode, x.Month),
                StringComparer.OrdinalIgnoreCase);
            if (commentByKey.Keys.Any(x => !previewRowsByKey.ContainsKey(x)))
                return (false, "The import comments do not match the current preview. Please preview the workbook again.");

            foreach (var row in preview.Rows)
            {
                if (!commentByKey.TryGetValue(BuildExpensePlanImportCommentKey(row.AccountCode, row.Month), out var comment))
                    continue;

                row.ImportedBudgetRemark = NormalizeRemark(comment.BudgetRemark);
                row.ImportedBudgetRevRemark = NormalizeRemark(comment.BudgetRevRemark);
                row.BudgetRemarkChanged = !string.Equals(row.CurrentBudgetRemark, row.ImportedBudgetRemark, StringComparison.Ordinal);
                row.BudgetRevRemarkChanged = !string.Equals(row.CurrentBudgetRevRemark, row.ImportedBudgetRevRemark, StringComparison.Ordinal);
            }

            var accountCodes = preview.Rows
                .Select(x => x.AccountCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var maps = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(x => x.map_gl_dept_isactive)
                .Where(x => x.dept_cmb2code == preview.DeptCode)
                .Where(x => x.account_code != null && accountCodes.Contains(x.account_code.Trim()))
                .Select(x => new { x.map_gl_dept_id, AccountCode = x.account_code!.Trim() })
                .ToListAsync();

            var mapByAccountCode = maps
                .GroupBy(x => x.AccountCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().map_gl_dept_id, StringComparer.OrdinalIgnoreCase);
            if (mapByAccountCode.Count != accountCodes.Count)
                return (false, "One or more imported GL codes are no longer mapped to your department. Please preview the workbook again.");

            var mapIds = maps.Select(x => x.map_gl_dept_id).ToList();
            var previousActualByMapMonth = (await _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == year - 1)
                .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                .Where(x => mapIds.Contains(x.map_gl_dept_id))
                .Select(x => new
                {
                    x.map_gl_dept_id,
                    x.expense_month,
                    ActualAmount = x.expense_actual_freeze ?? x.expense_actual
                })
                .ToListAsync())
                .GroupBy(x => (x.map_gl_dept_id, x.expense_month))
                .ToDictionary(x => x.Key, x => x.Sum(y => y.ActualAmount));

            var missingPlanNotes = preview.Rows
                .Where(x => x.BudgetChanged && x.ImportedBudget > 0m)
                .Where(x =>
                {
                    var mapId = mapByAccountCode[x.AccountCode];
                    var hasPreviousActual = previousActualByMapMonth.TryGetValue((mapId, x.Month), out var previousActual);
                    var isNewPlanAmount = (!hasPreviousActual || previousActual == 0m) && x.ImportedBudget > 0m;
                    var isOverFivePercent = hasPreviousActual && previousActual != 0m &&
                        IsOverFivePercent(x.ImportedBudget, previousActual);
                    return (isNewPlanAmount || isOverFivePercent) && string.IsNullOrWhiteSpace(x.ImportedBudgetRemark);
                })
                .Select(x => $"{x.AccountCode} (month {x.Month})")
                .ToList();
            if (missingPlanNotes.Count > 0)
            {
                return (false,
                    $"Add a Plan Comment in the import preview for: {string.Join(", ", missingPlanNotes.Take(10))}"
                    + (missingPlanNotes.Count > 10 ? $" (+{missingPlanNotes.Count - 10} more)" : string.Empty));
            }

            var missingRevisionComments = preview.Rows
                .Where(x => x.ImportedBudgetRev != x.ImportedBudget)
                .Where(x => string.IsNullOrWhiteSpace(x.ImportedBudgetRevRemark))
                .Select(x => $"{x.AccountCode} (month {x.Month})")
                .ToList();
            if (missingRevisionComments.Count > 0)
            {
                return (false,
                    $"Add a Revision Comment in the import preview for: {string.Join(", ", missingRevisionComments.Take(10))}"
                    + (missingRevisionComments.Count > 10 ? $" (+{missingRevisionComments.Count - 10} more)" : string.Empty));
            }

            await using var transaction = await _s1context.Database.BeginTransactionAsync();
            try
            {
                // The annual freeze may have changed while the preview dialog was open.
                if (await IsExpensePlanFrozenAsync(year))
                {
                    await transaction.RollbackAsync();
                    return (false, "The Annual Plan was frozen while this import was being confirmed. No values were changed.");
                }

                var existingExpenses = await _s1context.TrnExpenses
                    .Where(x => x.expense_isactive)
                    .Where(x => x.expense_year == year)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Where(x => mapIds.Contains(x.map_gl_dept_id))
                    .ToListAsync();
                var expenseByMapMonth = existingExpenses
                    .GroupBy(x => (x.map_gl_dept_id, x.expense_month))
                    .ToDictionary(x => x.Key, x => x.OrderByDescending(y => y.expense_id).First());

                var frozenMonthStates = (await _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(x => x.expense_isactive && x.expense_year == year)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Select(x => new { Month = x.expense_month, x.expense_isfrozen, x.frozen_by, x.frozen_date })
                    .ToListAsync())
                    .GroupBy(x => x.Month)
                    .Where(x => x.All(y => y.expense_isfrozen))
                    .ToDictionary(
                        x => x.Key,
                        x =>
                        {
                            var latest = x.OrderByDescending(y => y.frozen_date).First();
                            return (FrozenBy: latest.frozen_by, FrozenDate: latest.frozen_date);
                        });

                // Resolved once, above both loops: the person code does not vary across an
                // import, so this was one Tiger HR round trip per row per audit column.
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var importedRows = new List<(ExpensePlanImportPreviewRow Row, TrnExpenseModel Expense)>();
                var skippedFrozenMonths = new SortedSet<int>();
                foreach (var row in preview.Rows)
                {
                    var mapId = mapByAccountCode[row.AccountCode];
                    expenseByMapMonth.TryGetValue((mapId, row.Month), out var existingExpense);

                    // A revision-only change can still need a new TrnExpense row. Its original
                    // Plan remains the imported Plan amount (normally zero in that case).
                    var planAmount = row.BudgetChanged
                        ? row.ImportedBudget
                        : existingExpense?.expense_plan ?? row.ImportedBudget;
                    var expense = await UpsertExpensePlanAsync(
                        expenseByMapMonth,
                        frozenMonthStates,
                        year,
                        row.Month,
                        mapId,
                        planAmount,
                        row.ImportedBudgetRemark,
                        modifierName);

                    // null = the month is frozen and was left as it stands. Skipping the row
                    // here also keeps it out of the version loop below, so neither the Original
                    // nor the Revision rows of a closed month are rewritten.
                    if (expense == null)
                    {
                        skippedFrozenMonths.Add(row.Month);
                        continue;
                    }

                    importedRows.Add((row, expense));
                }

                await _s1context.SaveChangesAsync();

                var importedExpenseIds = importedRows.Select(x => x.Expense.expense_id).Distinct().ToList();
                var versions = await _s1context.TrnExpenseVersion
                    .Where(x => importedExpenseIds.Contains(x.expense_id))
                    .ToListAsync();
                var versionsByExpense = versions
                    .GroupBy(x => x.expense_id)
                    .ToDictionary(x => x.Key, x => x.ToList());

                var planChangeCount = 0;
                var revisionChangeCount = 0;
                foreach (var imported in importedRows)
                {
                    var row = imported.Row;
                    var expense = imported.Expense;
                    if (!versionsByExpense.TryGetValue(expense.expense_id, out var expenseVersions))
                    {
                        expenseVersions = new List<TrnExpenseVersionModel>();
                        versionsByExpense[expense.expense_id] = expenseVersions;
                    }

                    var original = expenseVersions
                        .Where(x => x.expense_version_type == "Original")
                        .OrderBy(x => x.expense_version_no ?? 0)
                        .ThenBy(x => x.expense_version_id)
                        .FirstOrDefault();
                    var currentRevision = expenseVersions
                        .Where(x => x.expense_version_type == "Revision" && x.expense_version_iscurrent)
                        .OrderByDescending(x => x.expense_version_no ?? 0)
                        .ThenByDescending(x => x.expense_version_id)
                        .FirstOrDefault();
                    var importedPlanRemark = NormalizeRemark(row.ImportedBudgetRemark);

                    if (original == null)
                    {
                        original = new TrnExpenseVersionModel
                        {
                            expense_id = expense.expense_id,
                            expense_version_no = 1,
                            expense_version_type = "Original",
                            expense_version_amount = expense.expense_plan,
                            expense_version_remark = importedPlanRemark,
                            expense_version_iscurrent = currentRevision == null,
                            created_by = modifierName,
                            created_date = DateTimeHelper.NowUnspecified,
                            modified_by = modifierName,
                            modified_date = DateTimeHelper.NowUnspecified
                        };
                        _s1context.TrnExpenseVersion.Add(original);
                        expenseVersions.Add(original);
                    }
                    else if (row.BudgetChanged || row.BudgetRemarkChanged)
                    {
                        original.expense_version_amount = expense.expense_plan;
                        original.expense_version_remark = importedPlanRemark;
                        original.expense_version_iscurrent = currentRevision == null;
                        original.modified_by = modifierName;
                        original.modified_date = DateTimeHelper.NowUnspecified;
                        planChangeCount++;
                    }

                    var importedRevisionRemark = NormalizeRemark(row.ImportedBudgetRevRemark);
                    var revisionNeedsSaving = currentRevision == null
                        ? row.ImportedBudgetRev != expense.expense_plan || importedRevisionRemark != null
                        : currentRevision.expense_version_amount != row.ImportedBudgetRev ||
                          !string.Equals(NormalizeRemark(currentRevision.expense_version_remark), importedRevisionRemark, StringComparison.Ordinal);
                    if (!revisionNeedsSaving)
                        continue;

                    foreach (var version in expenseVersions.Where(x => x.expense_version_iscurrent))
                    {
                        version.expense_version_iscurrent = false;
                        version.modified_by = modifierName;
                        version.modified_date = DateTimeHelper.NowUnspecified;
                    }

                    var nextVersionNo = expenseVersions.Count == 0
                        ? 1
                        : expenseVersions.Max(x => x.expense_version_no ?? 0) + 1;
                    var revision = new TrnExpenseVersionModel
                    {
                        expense_id = expense.expense_id,
                        expense_version_no = nextVersionNo,
                        expense_version_type = "Revision",
                        expense_version_amount = row.ImportedBudgetRev,
                        expense_version_remark = importedRevisionRemark,
                        expense_version_iscurrent = true,
                        created_by = modifierName,
                        created_date = DateTimeHelper.NowUnspecified,
                        modified_by = modifierName,
                        modified_date = DateTimeHelper.NowUnspecified
                    };
                    _s1context.TrnExpenseVersion.Add(revision);
                    expenseVersions.Add(revision);
                    revisionChangeCount++;
                }

                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true,
                    $"Imported {importedRows.Count} changed GL/month row(s). " +
                    $"Plan/Plan Note updates: {planChangeCount}. Revision updates: {revisionChangeCount}." +
                    (preview.ResetToZeroCount > 0 ? $" Missing GL/month values reset to 0: {preview.ResetToZeroCount}." : string.Empty) +
                    (skippedFrozenMonths.Count > 0
                        ? $" Skipped {preview.Rows.Count - importedRows.Count} row(s) in frozen month(s): {string.Join(", ", skippedFrozenMonths)}."
                        : string.Empty));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private static string BuildExpensePlanImportCommentKey(string accountCode, int month)
            => $"{accountCode.Trim()}|{month}";
    }
}
