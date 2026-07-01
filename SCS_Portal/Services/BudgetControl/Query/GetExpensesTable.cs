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

        public string? Comment { get; set; }
        public bool IsFrozen { get; set; }

        public string? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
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

    internal class ExpenseSummary
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }

        public decimal Budget { get; set; }
        public decimal Actual { get; set; }

        public string? Comment { get; set; }
        public bool IsFrozen { get; set; }
    }

    public partial class BudgetControlService
    {
        public async Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p)
        {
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

                    Comment = g
                        .OrderByDescending(x => x.expense_id)
                        .Select(x => x.expense_remark)
                        .FirstOrDefault(),

                    IsFrozen = g.Any(x => x.expense_isfrozen)
                })
                .ToListAsync();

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

                    Comment = null,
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
                row.BudgetRev = exp.Budget;
                row.HasRevision = false;

                row.Actual = exp.Actual;

                row.Comment = exp.Comment;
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