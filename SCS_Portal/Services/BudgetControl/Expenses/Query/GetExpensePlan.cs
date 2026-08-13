using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class ExpensesPlanParams
    {
        public int Year { get; set; }
        public string? DeptCode { get; set; }
        public string DeptName { get; set; } = string.Empty;
    }

    public class ExpensesPlanRow
    {
        public int MapGlDeptId { get; set; }

        public string AccountCode { get; set; } = string.Empty;
        public string DeptCode { get; set; } = string.Empty;

        public string AccountDescription { get; set; } = string.Empty;
        public string AccountDescriptionTh { get; set; } = string.Empty;

        public decimal Month1 { get; set; }
        public string? Month1Remark { get; set; }
        public decimal Month2 { get; set; }
        public string? Month2Remark { get; set; }
        public decimal Month3 { get; set; }
        public string? Month3Remark { get; set; }
        public decimal Month4 { get; set; }
        public string? Month4Remark { get; set; }
        public decimal Month5 { get; set; }
        public string? Month5Remark { get; set; }
        public decimal Month6 { get; set; }
        public string? Month6Remark { get; set; }
        public decimal Month7 { get; set; }
        public string? Month7Remark { get; set; }
        public decimal Month8 { get; set; }
        public string? Month8Remark { get; set; }
        public decimal Month9 { get; set; }
        public string? Month9Remark { get; set; }
        public decimal Month10 { get; set; }
        public string? Month10Remark { get; set; }
        public decimal Month11 { get; set; }
        public string? Month11Remark { get; set; }
        public decimal Month12 { get; set; }
        public string? Month12Remark { get; set; }

        public decimal Total { get; set; }

    }

    public class ExpensesPlanResponse
    {
        public int Year { get; set; }
        public string DeptCode { get; set; } = string.Empty;
        public string DeptName { get; set; } = string.Empty;
        public bool IsPlanFrozen { get; set; }

        public List<ExpensesPlanRow> Rows { get; set; } = new();

        public decimal TotalMonth1 { get; set; }
        public decimal TotalMonth2 { get; set; }
        public decimal TotalMonth3 { get; set; }
        public decimal TotalMonth4 { get; set; }
        public decimal TotalMonth5 { get; set; }
        public decimal TotalMonth6 { get; set; }
        public decimal TotalMonth7 { get; set; }
        public decimal TotalMonth8 { get; set; }
        public decimal TotalMonth9 { get; set; }
        public decimal TotalMonth10 { get; set; }
        public decimal TotalMonth11 { get; set; }
        public decimal TotalMonth12 { get; set; }

        public decimal GrandTotal { get; set; }
    }

    internal class ExpensesPlanRaw
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Month { get; set; }
        public decimal Plan { get; set; }
    }

    public partial class ExpensesService
    {
        public async Task<ExpensesPlanResponse> GetExpensesPlanAsync(ExpensesPlanParams p)
        {
            var isPlanFrozen = await IsExpensePlanFrozenAsync(p.Year);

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

            var mapGlDeptIds = masterRows
                .Select(x => x.map_gl_dept_id)
                .Distinct()
                .ToList();

            var expenseQuery = _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == p.Year)
                .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id));

            var expenseRows = new List<ExpensesPlanRaw>();

            if (mapGlDeptIds.Count > 0)
            {
                expenseRows = await expenseQuery
                    .Select(x => new ExpensesPlanRaw
                    {
                        ExpenseId = x.expense_id,
                        MapGlDeptId = x.map_gl_dept_id,
                        Month = x.expense_month,
                        Plan = x.expense_plan
                    })
                    .ToListAsync();
            }

            var originalRemarkDict = new Dictionary<int, string?>();

            if (mapGlDeptIds.Count > 0)
            {
                // Joined against expenseQuery rather than an id list built in memory: a `Contains`
                // over a large list is translated to OPENJSON, which the database rejects at its
                // compatibility level. Viewing every department at once puts thousands of ids in
                // that list, so this query would fail exactly where it is needed most.
                var originalRemarkRows = await _s1context.TrnExpenseVersion
                    .AsNoTracking()
                    .Where(x => x.expense_version_type == "Original")
                    .Join(expenseQuery,
                          v => v.expense_id,
                          e => e.expense_id,
                          (v, e) => new
                          {
                              v.expense_id,
                              v.expense_version_id,
                              VersionNo = v.expense_version_no ?? 0,
                              Remark = v.expense_version_remark
                          })
                    .ToListAsync();

                originalRemarkDict = originalRemarkRows
                    .GroupBy(x => x.expense_id)
                    .ToDictionary(
                        g => g.Key,
                        g => g
                            .OrderByDescending(x => x.VersionNo)
                            .ThenByDescending(x => x.expense_version_id)
                            .Select(x => x.Remark)
                            .FirstOrDefault()
                    );
            }

            var remarkDict = expenseRows
                .GroupBy(x => new { x.MapGlDeptId, x.Month })
                .ToDictionary(
                    g => (g.Key.MapGlDeptId, g.Key.Month),
                    g => originalRemarkDict.TryGetValue(g.First().ExpenseId, out var remark)
                        ? remark
                        : null
                );

            var planDict = expenseRows
                .GroupBy(x => new { x.MapGlDeptId, x.Month })
                .ToDictionary(
                    g => (g.Key.MapGlDeptId, g.Key.Month),
                    g => g.Sum(x => x.Plan)
                );

            var rows = masterRows
                .Select(x =>
                {
                    var month1 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 1);
                    var month2 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 2);
                    var month3 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 3);
                    var month4 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 4);
                    var month5 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 5);
                    var month6 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 6);
                    var month7 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 7);
                    var month8 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 8);
                    var month9 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 9);
                    var month10 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 10);
                    var month11 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 11);
                    var month12 = GetAnnualPlanAmount(planDict, x.map_gl_dept_id, 12);

                    var month1Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 1);
                    var month2Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 2);
                    var month3Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 3);
                    var month4Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 4);
                    var month5Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 5);
                    var month6Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 6);
                    var month7Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 7);
                    var month8Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 8);
                    var month9Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 9);
                    var month10Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 10);
                    var month11Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 11);
                    var month12Remark = GetAnnualPlanRemark(remarkDict, x.map_gl_dept_id, 12);

                    return new ExpensesPlanRow
                    {
                        MapGlDeptId = x.map_gl_dept_id,

                        AccountCode = x.account_code ?? string.Empty,
                        DeptCode = x.dept_cmb2code ?? string.Empty,

                        AccountDescription = string.Empty,
                        AccountDescriptionTh = string.Empty,

                        Month1 = month1,
                        Month1Remark = month1Remark,
                        Month2 = month2,
                        Month2Remark = month2Remark,
                        Month3 = month3,
                        Month3Remark = month3Remark,
                        Month4 = month4,
                        Month4Remark = month4Remark,
                        Month5 = month5,
                        Month5Remark = month5Remark,
                        Month6 = month6,
                        Month6Remark = month6Remark,
                        Month7 = month7,
                        Month7Remark = month7Remark,
                        Month8 = month8,
                        Month8Remark = month8Remark,
                        Month9 = month9,
                        Month9Remark = month9Remark,
                        Month10 = month10,
                        Month10Remark = month10Remark,
                        Month11 = month11,
                        Month11Remark = month11Remark,
                        Month12 = month12,
                        Month12Remark = month12Remark,

                        Total = month1 + month2 + month3 + month4 + month5 + month6 + month7 + month8 + month9 + month10 + month11 + month12
                    };
                })
                .ToList();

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

            return new ExpensesPlanResponse
            {
                Year = p.Year,
                DeptCode = p.DeptCode ?? string.Empty,
                DeptName = p.DeptName,
                IsPlanFrozen = isPlanFrozen,

                Rows = rows,

                TotalMonth1 = rows.Sum(x => x.Month1),
                TotalMonth2 = rows.Sum(x => x.Month2),
                TotalMonth3 = rows.Sum(x => x.Month3),
                TotalMonth4 = rows.Sum(x => x.Month4),
                TotalMonth5 = rows.Sum(x => x.Month5),
                TotalMonth6 = rows.Sum(x => x.Month6),
                TotalMonth7 = rows.Sum(x => x.Month7),
                TotalMonth8 = rows.Sum(x => x.Month8),
                TotalMonth9 = rows.Sum(x => x.Month9),
                TotalMonth10 = rows.Sum(x => x.Month10),
                TotalMonth11 = rows.Sum(x => x.Month11),
                TotalMonth12 = rows.Sum(x => x.Month12),

                GrandTotal = rows.Sum(x => x.Total)
            };
        }

        private static decimal GetAnnualPlanAmount(Dictionary<(int MapGlDeptId, int Month), decimal> planDict, int mapGlDeptId, int month)
        {
            return planDict.TryGetValue((mapGlDeptId, month), out var amount)
                ? amount
                : 0;
        }
        private static string? GetAnnualPlanRemark(Dictionary<(int MapGlDeptId, int Month), string?> remarkDict, int mapGlDeptId, int month)
        {
            return remarkDict.TryGetValue((mapGlDeptId, month), out var remark)
                ? remark
                : null;
        }
    }
}
