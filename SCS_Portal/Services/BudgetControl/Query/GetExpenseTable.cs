using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    public class ExpensesTableParams
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string? DeptCode { get; set; }
    }

    public class ExpensesTableRow
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }

        public string AccountCode { get; set; } = string.Empty;
        public string DeptCode { get; set; } = string.Empty;

        public string AccountDescription { get; set; } = string.Empty;
        public string AccountDescriptionTh { get; set; } = string.Empty;

        public decimal Budget { get; set; }
        public decimal BudgetRev { get; set; }
        public bool HasRevision { get; set; }

        public decimal BgtVsRev { get; set; }
        public decimal BgtVsRevPct { get; set; }

        public decimal Actual { get; set; }

        public decimal BgtVsAct { get; set; }
        public decimal BgtVsActPct { get; set; }

        public decimal BgtRevVsAct { get; set; }
        public decimal BgtRevVsActPct { get; set; }
        public string? BudgetComment { get; set; }
        public string? RevisionComment { get; set; }
        public string? ActualComment { get; set; }
        public bool IsFrozen { get; set; }

        public string? CreatedBy { get; set; }
        public DateTime? CreatedDate { get; set; }
        public string? ModifiedBy { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class ExpensesTableResponse
    {
        public List<ExpensesTableRow> Rows { get; set; } = new();

        public decimal TotalBudget { get; set; }
        public decimal TotalBudgetRev { get; set; }

        public decimal TotalBgtVsRev { get; set; }
        public decimal TotalBgtVsRevPct { get; set; }

        public decimal TotalActual { get; set; }

        public decimal TotalBgtVsAct { get; set; }
        public decimal TotalBgtVsActPct { get; set; }

        public decimal TotalBgtRevVsAct { get; set; }
        public decimal TotalBgtRevVsActPct { get; set; }
    }

    internal class ExpenseRaw
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public decimal Budget { get; set; }
        public decimal Actual { get; set; }
        public string? ActualComment { get; set; }
        public bool IsFrozen { get; set; }

    }

    internal class ExpenseVersionRaw
    {
        public int ExpenseVersionId { get; set; }
        public int ExpenseId { get; set; }
        public int VersionNo { get; set; }
        public decimal BudgetRev { get; set; }
        public string? VersionRemark { get; set; }
    }

    internal class ExpenseSummary
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public decimal Budget { get; set; }
        public decimal BudgetRev { get; set; }
        public bool HasRevision { get; set; }
        public decimal Actual { get; set; }
        public string? BudgetComment { get; set; }
        public string? RevisionComment { get; set; }
        public string? ActualComment { get; set; }
        public bool IsFrozen { get; set; }
    }

    public partial class BudgetControlService
    {
        public async Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p)
        {
            var expenseQuery = _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == p.Year);

            if (p.Month > 0)
            {
                expenseQuery = expenseQuery.Where(x => x.expense_month == p.Month);
            }

            var expenseRows = await expenseQuery
                .Select(x => new ExpenseRaw
                {
                    ExpenseId = x.expense_id,
                    MapGlDeptId = x.map_gl_dept_id,
                    Budget = x.expense_plan,
                    Actual = (decimal?)x.expense_actual ?? 0,
                    ActualComment = x.expense_remark,
                    IsFrozen = x.expense_isfrozen
                })
                .ToListAsync();

            var expenseIds = expenseRows
                .Select(x => x.ExpenseId)
                .Distinct()
                .ToList();

            var versionRows = new List<ExpenseVersionRaw>();
            var budgetVersionRows = new List<ExpenseVersionRaw>();

            if (expenseIds.Count > 0)
            {
                versionRows = await _s1context.TrnExpenseVersion
                    .AsNoTracking()
                    .Where(x => expenseIds.Contains(x.expense_id))
                    .Where(x => x.expense_version_iscurrent)
                    .Where(x => x.expense_version_type == "Revision")
                    .Select(x => new ExpenseVersionRaw
                    {
                        ExpenseVersionId = x.expense_version_id,
                        ExpenseId = x.expense_id,
                        VersionNo = x.expense_version_no ?? 0,
                        BudgetRev = x.expense_version_plan,
                        VersionRemark = x.expense_version_remark
                    })
                    .ToListAsync();

                budgetVersionRows = await _s1context.TrnExpenseVersion
                    .AsNoTracking()
                    .Where(x => expenseIds.Contains(x.expense_id))
                    .Where(x => x.expense_version_type == "Original")
                    .Select(x => new ExpenseVersionRaw
                    {
                        ExpenseVersionId = x.expense_version_id,
                        ExpenseId = x.expense_id,
                        VersionNo = x.expense_version_no ?? 0,
                        BudgetRev = x.expense_version_plan,
                        VersionRemark = x.expense_version_remark
                    })
                    .ToListAsync();
            }

            var versionDict = versionRows
                .GroupBy(x => x.ExpenseId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.VersionNo)
                        .ThenByDescending(x => x.ExpenseVersionId)
                        .First()
                );

            var budgetVersionDict = budgetVersionRows
                .GroupBy(x => x.ExpenseId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.VersionNo)
                        .ThenByDescending(x => x.ExpenseVersionId)
                        .First()
                );

            var expenseSummaryList = expenseRows
                .GroupBy(x => x.MapGlDeptId)
                .Select(g =>
                {
                    var latestExpense = g
                        .OrderByDescending(x => x.ExpenseId)
                        .First();

                    versionDict.TryGetValue(latestExpense.ExpenseId, out var latestVersion);
                    budgetVersionDict.TryGetValue(latestExpense.ExpenseId, out var originalVersion);

                    var budgetComment = originalVersion?.VersionRemark;
                    var actualComment = latestExpense.ActualComment;
                    var revisionComment = latestVersion?.VersionRemark;

                    return new ExpenseSummary
                    {
                        ExpenseId = latestExpense.ExpenseId,
                        MapGlDeptId = g.Key,
                        Budget = g.Sum(x => x.Budget),
                        BudgetRev = g.Sum(x =>
                            versionDict.TryGetValue(x.ExpenseId, out var version)
                                ? version.BudgetRev
                                : x.Budget
                        ),
                        HasRevision = g.Any(x => versionDict.ContainsKey(x.ExpenseId)),
                        Actual = g.Sum(x => x.Actual),
                        BudgetComment = budgetComment,
                        RevisionComment = revisionComment,
                        ActualComment = actualComment,
                        IsFrozen = g.Any(x => x.IsFrozen)
                    };
                })
                .ToList();

            var expenseDict = expenseSummaryList
                .ToDictionary(x => x.MapGlDeptId, x => x);

            var masterRows = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(x => x.map_gl_dept_isactive)
                .Where(x => string.IsNullOrWhiteSpace(p.DeptCode) || x.dept_cmb2code == p.DeptCode)
                .OrderBy(x => x.account_code)
                .Select(x => new
                {
                    x.map_gl_dept_id,
                    x.account_code,
                    x.dept_cmb2code
                })
                .ToListAsync();

            var rows = masterRows
                .Select(x => new ExpensesTableRow
                {
                    ExpenseId = 0,
                    MapGlDeptId = x.map_gl_dept_id,

                    AccountCode = x.account_code ?? string.Empty,
                    DeptCode = x.dept_cmb2code ?? string.Empty,

                    AccountDescription = string.Empty,
                    AccountDescriptionTh = string.Empty,

                    Budget = 0,
                    BudgetRev = 0,
                    HasRevision = false,

                    BgtVsRev = 0,
                    BgtVsRevPct = 0,

                    Actual = 0,

                    BgtVsAct = 0,
                    BgtVsActPct = 0,

                    BgtRevVsAct = 0,
                    BgtRevVsActPct = 0,

                    BudgetComment = null,
                    RevisionComment = null,
                    ActualComment = null,
                    IsFrozen = false,

                    CreatedBy = null,
                    CreatedDate = DateTime.MinValue,
                    ModifiedBy = null,
                    ModifiedDate = null
                })
                .ToList();

            foreach (var row in rows)
            {
                if (!expenseDict.TryGetValue(row.MapGlDeptId, out var exp))
                {
                    continue;
                }

                row.ExpenseId = exp.ExpenseId;
                row.Budget = exp.Budget;
                row.BudgetRev = exp.BudgetRev;
                row.HasRevision = exp.HasRevision;
                row.Actual = exp.Actual;
                row.BudgetComment = exp.BudgetComment;  
                row.RevisionComment = exp.RevisionComment;
                row.ActualComment = exp.ActualComment;
                row.IsFrozen = exp.IsFrozen;

                row.BgtVsRev = row.Budget - row.BudgetRev;
                row.BgtVsRevPct = row.Budget != 0
                    ? Math.Round(row.BudgetRev / row.Budget * 100, 0)
                    : 0;

                row.BgtVsAct = row.Budget - row.Actual;
                row.BgtVsActPct = row.Budget != 0
                    ? Math.Round(row.Actual / row.Budget * 100, 0)
                    : 0;

                row.BgtRevVsAct = row.BudgetRev - row.Actual;
                row.BgtRevVsActPct = row.BudgetRev != 0
                    ? Math.Round(row.Actual / row.BudgetRev * 100, 0)
                    : 0;
            }

            var accountCodes = rows
                .Select(x => x.AccountCode)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            Dictionary<string, (string? name, string? nameTh)> accountNameDict = new();

            try
            {
                accountNameDict = await _glAccountService.GetAccountNamesAsync(accountCodes);
            }
            catch
            {
                accountNameDict = new Dictionary<string, (string? name, string? nameTh)>();
            }

            foreach (var row in rows)
            {
                if (accountNameDict.TryGetValue(row.AccountCode, out var account))
                {
                    row.AccountDescription = account.name ?? row.AccountCode;
                    row.AccountDescriptionTh = account.nameTh ?? string.Empty;
                }
                else
                {
                    row.AccountDescription = row.AccountCode;
                    row.AccountDescriptionTh = string.Empty;
                }
            }

            var totalBudget = rows.Sum(x => x.Budget);
            var totalBudgetRev = rows.Sum(x => x.BudgetRev);
            var totalActual = rows.Sum(x => x.Actual);

            return new ExpensesTableResponse
            {
                Rows = rows,

                TotalBudget = totalBudget,
                TotalBudgetRev = totalBudgetRev,

                TotalBgtVsRev = totalBudget - totalBudgetRev,
                TotalBgtVsRevPct = totalBudget != 0
                    ? Math.Round(totalBudgetRev / totalBudget * 100, 0)
                    : 0,

                TotalActual = totalActual,

                TotalBgtVsAct = totalBudget - totalActual,
                TotalBgtVsActPct = totalBudget != 0
                    ? Math.Round(totalActual / totalBudget * 100, 0)
                    : 0,

                TotalBgtRevVsAct = totalBudgetRev - totalActual,
                TotalBgtRevVsActPct = totalBudgetRev != 0
                    ? Math.Round(totalActual / totalBudgetRev * 100, 0)
                    : 0
            };
        }
    }
}