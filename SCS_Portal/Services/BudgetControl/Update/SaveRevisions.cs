using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> SaveRevisionsAsync(Dictionary<int, decimal> revisions, string employeeId)
        {
            try
            {
                var modifier = await _tigercontext.PNT_Person
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);
                var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employeeId;

                var expenseIds = revisions.Keys.ToList();

                // 1. Fetch existing active revisions
                var existingRevisions = await _s1context.TrnExpenseVersion
                    .Where(v => expenseIds.Contains(v.expense_id)
                             && v.expense_version_iscurrent
                             && v.expense_version_type == "Revision")
                    .ToDictionaryAsync(v => v.expense_id);

                foreach (var kvp in revisions)
                {
                    var expenseId = kvp.Key;
                    var newPlan = kvp.Value;

                    if (existingRevisions.TryGetValue(expenseId, out var existing))
                    {
                        // Update existing revision
                        existing.expense_version_plan = newPlan;
                        existing.modified_by = modifierName;
                        existing.modified_date = DateTimeHelper.NowUnspecified;
                    }
                    else
                    {
                        // Insert new revision
                        var newRevision = new TrnExpenseVersionModel
                        {
                            expense_id = expenseId,
                            expense_version_plan = newPlan,
                            expense_version_type = "Revision",
                            expense_version_iscurrent = true,
                            expense_version_no = 1,
                            created_by = modifierName,
                            created_date = DateTimeHelper.NowUnspecified
                        };
                        _s1context.TrnExpenseVersion.Add(newRevision);
                    }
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
