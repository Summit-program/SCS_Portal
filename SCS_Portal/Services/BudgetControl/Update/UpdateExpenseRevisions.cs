using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> SaveRevisionsAsync(Dictionary<int, decimal> revisions, Dictionary<int, string?> remarks, string employeeId)
        {
            try
            {
                if (revisions == null || revisions.Count == 0)
                {
                    return (false, "No revision data.");
                }

                // Read-only query: employee data is used only to resolve modifier display name
                var modifier = await _tigercontext.PNT_Person
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);

                var modifierName = modifier != null
                    ? $"{modifier.FnameE} {modifier.LnameE}"
                    : employeeId;

                var now = DateTimeHelper.NowUnspecified;
                var expenseIds = revisions.Keys.ToList();

                // Read-only query: expenses are used only to read the original plan amount.
                // Do not update TrnExpense rows in this method.
                var expenses = await _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(x => expenseIds.Contains(x.expense_id))
                    .ToDictionaryAsync(x => x.expense_id);

                var versions = await _s1context.TrnExpenseVersion
                    .Where(x => expenseIds.Contains(x.expense_id))
                    .ToListAsync();

                var versionDict = versions
                    .GroupBy(x => x.expense_id)
                    .ToDictionary(
                        g => g.Key,
                        g => g.ToList()
                    );

                foreach (var kvp in revisions)
                {
                    var expenseId = kvp.Key;
                    var newPlan = kvp.Value;

                    if (!expenses.TryGetValue(expenseId, out var expense))
                    {
                        continue;
                    }

                    versionDict.TryGetValue(expenseId, out var expenseVersions);
                    expenseVersions ??= new List<TrnExpenseVersionModel>();

                    var currentVersions = expenseVersions
                        .Where(x => x.expense_version_iscurrent)
                        .ToList();

                    var currentVersion = currentVersions
                        .OrderByDescending(x => x.expense_version_no)
                        .FirstOrDefault();

                    var currentPlan = currentVersion?.expense_version_plan ?? expense.expense_plan;

                    var currentRevision = expenseVersions
                        .Where(x => x.expense_version_type == "Revision")
                        .Where(x => x.expense_version_iscurrent)
                        .OrderByDescending(x => x.expense_version_no)
                        .FirstOrDefault();

                    remarks ??= new Dictionary<int, string?>();

                    remarks.TryGetValue(expenseId, out var rowRemark);
                    rowRemark = rowRemark?.Trim();

                    var currentRemark = currentRevision?.expense_version_remark?.Trim();

                    var amountChanged = currentPlan != newPlan;
                    var commentChanged = (currentRemark ?? "") != (rowRemark ?? "");

                    if (!amountChanged && !commentChanged)
                    {
                        continue;
                    }

                    var hasOriginal = expenseVersions
                        .Any(x => x.expense_version_type == "Original");

                    if (!hasOriginal)
                    {
                        var originalVersion = new TrnExpenseVersionModel
                        {
                            expense_id = expenseId,
                            expense_version_plan = expense.expense_plan,
                            expense_version_type = "Original",
                            expense_version_iscurrent = false,
                            expense_version_no = 1,
                            created_by = modifierName,
                            created_date = now,
                            modified_by = modifierName,
                            modified_date = now
                        };

                        _s1context.TrnExpenseVersion.Add(originalVersion);
                        expenseVersions.Add(originalVersion);
                    }

                    foreach (var current in currentVersions)
                    {
                        current.expense_version_iscurrent = false;
                        current.modified_by = modifierName;
                        current.modified_date = now;
                    }

                    var nextVersionNo = expenseVersions.Any()
                        ? expenseVersions.Max(x => x.expense_version_no) + 1
                        : 2;

                    var newRevision = new TrnExpenseVersionModel
                    {
                        expense_id = expenseId,
                        expense_version_plan = newPlan,
                        expense_version_type = "Revision",
                        expense_version_iscurrent = true,
                        expense_version_no = nextVersionNo,
                        expense_version_remark = rowRemark, 
                        created_by = modifierName,
                        created_date = now,
                        modified_by = modifierName,
                        modified_date = now

                    };

                    _s1context.TrnExpenseVersion.Add(newRevision);
                    expenseVersions.Add(newRevision);
                }

                await _s1context.SaveChangesAsync();

                return (true, "Revisions saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}