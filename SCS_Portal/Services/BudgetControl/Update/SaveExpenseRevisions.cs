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
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var expenseIds = revisions.Keys.ToList();

                // 1. Fetch existing active revisions
                var versionRows = await _s1context.TrnExpenseVersion
                    .Where(v => expenseIds.Contains(v.expense_id))
                    .ToListAsync();

                remarks ??= new Dictionary<int, string?>();

                foreach (var kvp in revisions)
                {
                    var expenseId = kvp.Key;
                    var newPlan = kvp.Value;

                    remarks.TryGetValue(expenseId, out var rowRemark);
                    rowRemark = rowRemark?.Trim();

                    var expenseVersions = versionRows
                        .Where(v => v.expense_id == expenseId)
                        .ToList();

                    var currentVersion = expenseVersions
                        .Where(v => v.expense_version_iscurrent)
                        .OrderByDescending(v => v.expense_version_no ?? 0)
                        .ThenByDescending(v => v.expense_version_id)
                        .FirstOrDefault();

                    var currentRevision = expenseVersions
                        .Where(v => v.expense_version_iscurrent && v.expense_version_type == "Revision")
                        .OrderByDescending(v => v.expense_version_no ?? 0)
                        .ThenByDescending(v => v.expense_version_id)
                        .FirstOrDefault();

                    var compareVersion = currentRevision ?? currentVersion;
                    var currentPlan = compareVersion?.expense_version_amount ?? 0;
                    var currentRemark = compareVersion?.expense_version_remark?.Trim();

                    var amountChanged = currentPlan != newPlan;
                    var commentChanged = (currentRemark ?? "") != (rowRemark ?? "");

                    if (!amountChanged && !commentChanged)
                    {
                        continue;
                    }

                    if (newPlan < 0)
                    {
                        return (false, $"ยอด Revise ของ expense_id {expenseId} ห้ามติดลบ");
                    }

                    if (string.IsNullOrWhiteSpace(rowRemark))
                    {
                        return (false, $"กรุณาใส่ Revision Comment สำหรับ expense_id {expenseId}");
                    }

                    var nextVersionNo = (expenseVersions.Any()
                        ? expenseVersions.Max(v => v.expense_version_no ?? 0)
                        : 0) + 1;

                    foreach (var ver in expenseVersions.Where(v => v.expense_version_iscurrent))
                    {
                        ver.expense_version_iscurrent = false;
                        ver.modified_by = modifierName;
                        ver.modified_date = DateTimeHelper.NowUnspecified;
                    }

                    var newRevision = new TrnExpenseVersionModel
                    {
                        expense_id = expenseId,
                        expense_version_no = nextVersionNo,
                        expense_version_type = "Revision",
                        expense_version_amount = newPlan,
                        expense_version_remark = rowRemark,
                        expense_version_iscurrent = true,
                        created_by = modifierName,
                        created_date = DateTimeHelper.NowUnspecified
                    };

                    _s1context.TrnExpenseVersion.Add(newRevision);
         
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
