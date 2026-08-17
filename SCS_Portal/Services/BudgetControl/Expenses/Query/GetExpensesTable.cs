using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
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

        // English description from Odoo
        public string AccountDescription { get; set; } = string.Empty;

        // Thai description from Odoo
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
        public DateTime CreatedDate { get; set; }
        public string? ModifiedBy { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class ExpensesTableResponse
    {
        public List<ExpensesTableRow> Rows { get; set; } = new();

        public bool IsMonthFrozen { get; set; }
        public bool IsPlanFrozen { get; set; }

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

    internal class ExpenseVersionRow
    {
        public int ExpenseVersionId { get; set; }
        public int ExpenseId { get; set; }
        public int VersionNo { get; set; }
        public string VersionType { get; set; }
        public decimal BudgetRev { get; set; }
        public string? VersionRemark { get; set; }
        public bool IsCurrent { get; set; }
    }

    public partial class ExpensesService
    {
        public async Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p)
        {
            var isMonthFrozen = p.Month > 0 &&
                await IsExpenseMonthFrozenAsync(p.Year, p.Month);
            var isPlanFrozen = await IsExpensePlanFrozenAsync(p.Year);

            /*
             * Current Phase:
             *
             * MasMapGlDept
             * → เป็น Master ตั้งต้นของทุก GL ตามแผนก
             *
             * TrnExpense
             * → LEFT JOIN ผ่าน Dictionary เพื่อเติม Budget / Actual / Comment
             *
             * Odoo
             * → ดึง AccountName EN / TH แบบ batch
             *
             * หมายเหตุ:
             * - Query MasMapGlDept แบบ 2 ชั้น เพื่อเลี่ยง EF DateTime cast error
             * - ไม่ Select เข้า ExpensesTableRow ตรง ๆ ใน EF query
             */

            // ─────────────────────────────────────────────
            // 1. Query TrnExpense summary
            // ─────────────────────────────────────────────

            var expenseQuery = _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_isactive)
                .Where(x => x.expense_year == p.Year);

            // Month = 0 คือ Full Year
            // ถ้า Month > 0 ให้ดูเฉพาะเดือนนั้น
            if (p.Month > 0)
            {
                expenseQuery = expenseQuery.Where(x => x.expense_month == p.Month);
            }

            var expenseSummaryList = await expenseQuery
                .GroupBy(x => x.map_gl_dept_id)
                .Select(g => new ExpenseSummary
                {
                    MapGlDeptId = g.Key,

                    ExpenseId = g
                        .OrderByDescending(x => x.expense_id)
                        .Select(x => x.expense_id)
                        .FirstOrDefault(),

                    Budget = g.Sum(x => (decimal?)x.expense_plan) ?? 0,
                    Actual = g.Sum(x => (decimal?)x.expense_actual) ?? 0,

                    ActualComment = g
                        .OrderByDescending(x => x.expense_id)
                        .Select(x => x.expense_remark)
                        .FirstOrDefault(),

                    IsFrozen = g.Any(x => x.expense_isfrozen)
                })
                .ToListAsync();

            // Joined against expenseQuery rather than an id list built in memory: a `Contains` over a
            // large list is translated to OPENJSON, which the database rejects at its compatibility
            // level. This pulls versions for every expense in scope, a superset of the representative
            // ids picked above — the dictionaries below are keyed by ExpenseId and read only those.
            var versionRows = await _s1context.TrnExpenseVersion
                .AsNoTracking()
                .Join(expenseQuery,
                      v => v.expense_id,
                      e => e.expense_id,
                      (v, e) => new ExpenseVersionRow
                      {
                          ExpenseVersionId = v.expense_version_id,
                          ExpenseId = v.expense_id,
                          VersionNo = v.expense_version_no ?? 0,
                          VersionType = v.expense_version_type ?? string.Empty,
                          BudgetRev = v.expense_version_amount,
                          VersionRemark = v.expense_version_remark,
                          IsCurrent = v.expense_version_iscurrent
                      })
                .ToListAsync();

            var originalVersionDict = versionRows
                .Where(x => x.VersionType == "Original")
                .GroupBy(x => x.ExpenseId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.VersionNo)
                        .ThenByDescending(x => x.ExpenseVersionId)
                        .First()
                );

            var revisionVersionDict = versionRows
                .Where(x => x.VersionType == "Revision")
                .Where(x => x.IsCurrent)
                .GroupBy(x => x.ExpenseId)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.VersionNo)
                        .ThenByDescending(x => x.ExpenseVersionId)
                        .First()
                );

            foreach (var exp in expenseSummaryList)
            {
                originalVersionDict.TryGetValue(exp.ExpenseId, out var originalVersion);
                revisionVersionDict.TryGetValue(exp.ExpenseId, out var revisionVersion);

                exp.BudgetComment = originalVersion?.VersionRemark;

                exp.BudgetRev = revisionVersion?.BudgetRev ?? exp.Budget;
                exp.HasRevision = revisionVersion != null;
                exp.RevisionComment = revisionVersion?.VersionRemark;
            }

            var expenseDict = expenseSummaryList
                .ToDictionary(x => x.MapGlDeptId, x => x);

            // ─────────────────────────────────────────────
            // 2. Query MasMapGlDept เฉพาะ field ที่ใช้จริง
            // ─────────────────────────────────────────────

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

            // ─────────────────────────────────────────────
            // 3. Convert เป็น ExpensesTableRow ใน C# memory
            // ─────────────────────────────────────────────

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

            // ─────────────────────────────────────────────
            // 4. LEFT JOIN TrnExpense เข้า rows
            // ─────────────────────────────────────────────

            foreach (var row in rows)
            {
                if (!expenseDict.TryGetValue(row.MapGlDeptId, out var exp))
                {
                    continue;
                }

                row.ExpenseId = exp.ExpenseId;

                row.Budget = exp.Budget;

                // ตอนนี้ยังไม่เอา Version กลับมา
                // เลยให้ BudgetRev เท่ากับ Budget ไปก่อน
                row.BudgetRev = exp.BudgetRev;
                row.HasRevision = exp.HasRevision;

                row.Actual = exp.Actual;

                row.BudgetComment = exp.BudgetComment;
                row.RevisionComment = exp.RevisionComment;
                row.ActualComment = exp.ActualComment;

                row.IsFrozen = exp.IsFrozen;

                row.BgtVsRev = row.Budget - row.BudgetRev;
                row.BgtVsRevPct = row.Budget != 0
                    ? Math.Round(((row.Budget - row.BudgetRev) / row.Budget) * 100, 0)
                    : 0;

                row.BgtVsAct = row.Budget - row.Actual;
                row.BgtVsActPct = row.Budget != 0
                    ? Math.Round(((row.Budget - row.Actual) / row.Budget) * 100, 0)
                    : 0;

                row.BgtRevVsAct = row.BudgetRev - row.Actual;
                row.BgtRevVsActPct = row.BudgetRev != 0
                    ? Math.Round(((row.BudgetRev - row.Actual) / row.BudgetRev) * 100, 0)
                    : 0;
            }

            // ─────────────────────────────────────────────
            // 5. ดึง AccountName จาก Odoo แบบ batch
            // ─────────────────────────────────────────────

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
                // ถ้า Odoo มีปัญหา ให้หน้าเว็บยังขึ้น AccountCode ได้ก่อน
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

            // ─────────────────────────────────────────────
            // 6. Summary totals
            // ─────────────────────────────────────────────

            var totalBudget = rows.Sum(x => x.Budget);
            var totalBudgetRev = rows.Sum(x => x.BudgetRev);
            var totalActual = rows.Sum(x => x.Actual);

            return new ExpensesTableResponse
            {
                Rows = rows,
                IsMonthFrozen = isMonthFrozen,
                IsPlanFrozen = isPlanFrozen,

                TotalBudget = totalBudget,
                TotalBudgetRev = totalBudgetRev,

                TotalBgtVsRev = totalBudget - totalBudgetRev,
                TotalBgtVsRevPct = totalBudget != 0
                    ? Math.Round(((totalBudget - totalBudgetRev) / totalBudget) * 100, 0)
                    : 0,

                TotalActual = totalActual,

                TotalBgtVsAct = totalBudget - totalActual,
                TotalBgtVsActPct = totalBudget != 0
                    ? Math.Round(((totalBudget - totalActual) / totalBudget) * 100, 0)
                    : 0,

                TotalBgtRevVsAct = totalBudgetRev - totalActual,
                TotalBgtRevVsActPct = totalBudgetRev != 0
                    ? Math.Round(((totalBudgetRev - totalActual) / totalBudgetRev) * 100, 0)
                    : 0
            };
        }
    }
}
