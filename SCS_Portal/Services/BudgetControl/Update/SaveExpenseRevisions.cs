using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class SaveRevisionsRequest
    {
        public List<RevisionSaveItem> RevisionItems { get; set; } = new();
        public Dictionary<int, decimal>? BudgetPlans { get; set; }
    }

    public class RevisionSaveItem
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public decimal Amount { get; set; }
        public string? Remark { get; set; }
    }

    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> SaveRevisionsAsync(
            List<RevisionSaveItem> revisionItems,
            string employeeId,
            Dictionary<int, decimal>? budgetPlans = null)
        {
            try
            {
                await using var transaction = await _s1context.Database.BeginTransactionAsync();

                revisionItems ??= new List<RevisionSaveItem>();
                budgetPlans ??= new Dictionary<int, decimal>();

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                if (revisionItems.Count > 0)
                {
                    if (revisionItems.Any(x =>
                        x.ExpenseId < 0 ||
                        x.MapGlDeptId <= 0 ||
                        x.Year <= 0 ||
                        x.Month < 1 ||
                        x.Month > 12))
                    {
                        return (false, "One or more Revision rows have an invalid month or GL mapping.");
                    }

                    if (revisionItems.Any(x => x.Amount < 0))
                    {
                        return (false, "Revision amount cannot be negative.");
                    }

                    if (revisionItems.Any(x => string.IsNullOrWhiteSpace(x.Remark)))
                    {
                        return (false, "Please enter a Revision Comment for every changed GL.");
                    }

                    var hasDuplicateRows = revisionItems
                        .GroupBy(x => new { x.MapGlDeptId, x.Year, x.Month })
                        .Any(g => g.Count() > 1);

                    if (hasDuplicateRows)
                    {
                        return (false, "The Revision request contains the same GL and month more than once.");
                    }

                    var periods = revisionItems
                        .Select(x => new { x.Year, x.Month })
                        .Distinct()
                        .ToList();

                    foreach (var period in periods)
                    {
                        if (await IsExpenseMonthFrozenAsync(period.Year, period.Month))
                        {
                            return (false, "This month is frozen. Revisions cannot be changed.");
                        }
                    }

                    var mapGlDeptIds = revisionItems
                        .Select(x => x.MapGlDeptId)
                        .Distinct()
                        .ToList();

                    var mappings = await _s1context.MasMapGlDept
                        .AsNoTracking()
                        .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id))
                        .Where(x => x.map_gl_dept_isactive)
                        .ToListAsync();

                    if (mappings.Count != mapGlDeptIds.Count)
                    {
                        return (false, "One or more GL department mappings are invalid.");
                    }

                    if (!await IsAccountingUserAsync(employeeId))
                    {
                        var (deptCode, _, _) = await GetPersonDeptCodeAsync(employeeId);
                        var ownsAllMappings = !string.IsNullOrWhiteSpace(deptCode) &&
                            mappings.All(x => string.Equals(
                                x.dept_cmb2code,
                                deptCode,
                                StringComparison.OrdinalIgnoreCase));

                        if (!ownsAllMappings)
                        {
                            return (false, "You cannot revise another department.");
                        }
                    }

                    var years = revisionItems.Select(x => x.Year).Distinct().ToList();
                    var months = revisionItems.Select(x => x.Month).Distinct().ToList();

                    var candidateExpenses = await _s1context.TrnExpenses
                        .Where(x => x.expense_isactive)
                        .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id))
                        .Where(x => years.Contains(x.expense_year))
                        .Where(x => months.Contains(x.expense_month))
                        .ToListAsync();

                    var resolvedRows = new List<(RevisionSaveItem Item, TrnExpensesModel Expense)>();

                    foreach (var item in revisionItems)
                    {
                        TrnExpensesModel? expense;

                        if (item.ExpenseId > 0)
                        {
                            expense = candidateExpenses.FirstOrDefault(x =>
                                x.expense_id == item.ExpenseId &&
                                x.map_gl_dept_id == item.MapGlDeptId &&
                                x.expense_year == item.Year &&
                                x.expense_month == item.Month);

                            if (expense == null)
                            {
                                return (false, "An expense record does not match the selected month and GL.");
                            }
                        }
                        else
                        {
                            expense = candidateExpenses
                                .Where(x =>
                                    x.map_gl_dept_id == item.MapGlDeptId &&
                                    x.expense_year == item.Year &&
                                    x.expense_month == item.Month)
                                .OrderByDescending(x => x.expense_id)
                                .FirstOrDefault();
                        }

                        if (expense == null)
                        {
                            expense = new TrnExpensesModel
                            {
                                expense_year = item.Year,
                                expense_month = item.Month,
                                map_gl_dept_id = item.MapGlDeptId,
                                expense_plan = 0,
                                expense_actual = 0,
                                expense_actual_freeze = null,
                                expense_remark = null,
                                expense_isfrozen = false,
                                frozen_by = null,
                                frozen_date = null,
                                expense_isactive = true,
                                created_by = modifierName,
                                created_date = now,
                                modified_by = modifierName,
                                modified_date = now
                            };

                            await _s1context.TrnExpenses.AddAsync(expense);
                            candidateExpenses.Add(expense);
                        }
                        else if (expense.expense_isfrozen)
                        {
                            return (false, "This month is frozen. Revisions cannot be changed.");
                        }

                        resolvedRows.Add((item, expense));
                    }

                    // Assign IDs to on-demand TrnExpense rows before adding their versions.
                    await _s1context.SaveChangesAsync();

                    var revisionExpenseIds = resolvedRows
                        .Select(x => x.Expense.expense_id)
                        .Distinct()
                        .ToList();

                    var versionRows = await _s1context.TrnExpenseVersion
                        .Where(v => revisionExpenseIds.Contains(v.expense_id))
                        .ToListAsync();

                    foreach (var resolved in resolvedRows)
                    {
                        var item = resolved.Item;
                        var expense = resolved.Expense;
                        var rowRemark = item.Remark!.Trim();
                        var expenseVersions = versionRows
                            .Where(v => v.expense_id == expense.expense_id)
                            .ToList();

                        var currentRevision = expenseVersions
                            .Where(v =>
                                v.expense_version_iscurrent &&
                                v.expense_version_type == "Revision")
                            .OrderByDescending(v => v.expense_version_no ?? 0)
                            .ThenByDescending(v => v.expense_version_id)
                            .FirstOrDefault();

                        var currentAmount = currentRevision?.expense_version_amount ?? expense.expense_plan;
                        var currentRemark = currentRevision?.expense_version_remark?.Trim();

                        if (currentAmount == item.Amount &&
                            (currentRemark ?? "") == rowRemark)
                        {
                            continue;
                        }

                        if (expenseVersions.Count == 0)
                        {
                            _s1context.TrnExpenseVersion.Add(new TrnExpenseVersionModel
                            {
                                expense_id = expense.expense_id,
                                expense_version_no = 1,
                                expense_version_type = "Original",
                                expense_version_amount = expense.expense_plan,
                                expense_version_remark = null,
                                expense_version_iscurrent = false,
                                created_by = modifierName,
                                created_date = now,
                                modified_by = modifierName,
                                modified_date = now
                            });
                        }

                        foreach (var version in expenseVersions.Where(v => v.expense_version_iscurrent))
                        {
                            version.expense_version_iscurrent = false;
                            version.modified_by = modifierName;
                            version.modified_date = now;
                        }

                        var nextVersionNo = expenseVersions.Count == 0
                            ? 2
                            : expenseVersions.Max(v => v.expense_version_no ?? 0) + 1;

                        _s1context.TrnExpenseVersion.Add(new TrnExpenseVersionModel
                        {
                            expense_id = expense.expense_id,
                            expense_version_no = nextVersionNo,
                            expense_version_type = "Revision",
                            expense_version_amount = item.Amount,
                            expense_version_remark = rowRemark,
                            expense_version_iscurrent = true,
                            created_by = modifierName,
                            created_date = now,
                            modified_by = modifierName,
                            modified_date = now
                        });
                    }

                    // Make newly added versions visible to the Budget Plan block below.
                    await _s1context.SaveChangesAsync();
                }

                if (budgetPlans.Count > 0)
                {
                    if (!await IsAccountingUserAsync(employeeId))
                    {
                        return (false, "Accounting access is required to edit Budget Plan.");
                    }

                    var budgetExpenseIds = budgetPlans.Keys.ToList();

                    var budgetExpenses = await _s1context.TrnExpenses
                        .Where(x => budgetExpenseIds.Contains(x.expense_id))
                        .ToListAsync();

                    if (budgetExpenses.Count != budgetExpenseIds.Count)
                    {
                        return (false, "One or more Budget Plan rows were not found.");
                    }

                    var budgetYears = budgetExpenses
                        .Select(x => x.expense_year)
                        .Distinct()
                        .ToList();

                    foreach (var budgetYear in budgetYears)
                    {
                        if (await IsExpensePlanFrozenAsync(budgetYear))
                        {
                            return (false, "The Annual Plan is frozen for this Budget Year. Please use Revision.");
                        }
                    }

                    var budgetVersionRows = await _s1context.TrnExpenseVersion
                        .Where(v => budgetExpenseIds.Contains(v.expense_id))
                        .ToListAsync();

                    foreach (var item in budgetPlans)
                    {
                        var expenseId = item.Key;
                        var newPlan = item.Value;

                        if (newPlan < 0)
                        {
                            return (false, $"Budget Plan for expense_id {expenseId} cannot be negative.");
                        }

                        var expense = budgetExpenses.FirstOrDefault(x => x.expense_id == expenseId);
                        if (expense == null || expense.expense_plan == newPlan)
                        {
                            continue;
                        }

                        expense.expense_plan = newPlan;
                        expense.modified_by = modifierName;
                        expense.modified_date = now;

                        var originalVersion = budgetVersionRows
                            .Where(v =>
                                v.expense_id == expenseId &&
                                v.expense_version_type == "Original")
                            .OrderBy(v => v.expense_version_no ?? 0)
                            .FirstOrDefault();

                        if (originalVersion != null)
                        {
                            originalVersion.expense_version_amount = newPlan;
                            originalVersion.modified_by = modifierName;
                            originalVersion.modified_date = now;
                        }
                        else
                        {
                            var hasRevision = budgetVersionRows.Any(v =>
                                v.expense_id == expenseId &&
                                v.expense_version_type == "Revision");

                            _s1context.TrnExpenseVersion.Add(new TrnExpenseVersionModel
                            {
                                expense_id = expenseId,
                                expense_version_no = 1,
                                expense_version_type = "Original",
                                expense_version_amount = newPlan,
                                expense_version_remark = null,
                                expense_version_iscurrent = !hasRevision,
                                created_by = modifierName,
                                created_date = now,
                                modified_by = modifierName,
                                modified_date = now
                            });
                        }
                    }
                }

                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, "Revisions saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
