using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<List<string>> GetAccountCodesAsync()
        {
            return await _s1context.MasMapGlDept
                .AsNoTracking()
                .Select(m => m.account_code)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();
        }

        public async Task<ExpensesTableResponse> GetAccountCodesTableAsync(int year, int month)
        {
            // 1. Get all active distinct account codes from MasMapGlDept
            var activeCodes = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(m => m.map_gl_dept_isactive)
                .Select(m => m.account_code)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            if (activeCodes.Count == 0)
                return new ExpensesTableResponse();

            // 2. Query all active expenses for the selected year (optionally filtered by month)
            var expenseQuery = _s1context.TrnExpenses
                .AsNoTracking()
                .Where(e => e.expense_year == year
                         && e.expense_isactive);

            if (month > 0)
                expenseQuery = expenseQuery.Where(e => e.expense_month == month);

            // 2a. Load expenses — no correlated subquery for revisions
            var expenses = await expenseQuery
                .Select(e => new
                {
                    e.expense_id,
                    AccountCode = e.MapGlDept != null ? e.MapGlDept.account_code : string.Empty,
                    e.expense_plan,
                    e.expense_actual
                })
                .ToListAsync();

            // 2b. Load all current revisions in a single batch query (replaces per-row correlated subquery).
            // Joined against expenseQuery rather than an id list built in memory: a `Contains` over a
            // large list is translated to OPENJSON, which the database rejects at its compatibility
            // level, and it would ship thousands of ids across the wire on every page load.
            var revisionDict = await _s1context.TrnExpenseVersion
                .AsNoTracking()
                .Where(v => v.expense_version_iscurrent
                         && v.expense_version_type == "Revision")
                .Join(expenseQuery,
                      v => v.expense_id,
                      e => e.expense_id,
                      (v, e) => new { v.expense_id, v.expense_version_amount })
                .ToDictionaryAsync(v => v.expense_id, v => (decimal?)v.expense_version_amount);

            // 3. Group expenses by AccountCode
            var expensesByCode = expenses
                .GroupBy(e => e.AccountCode)
                .ToDictionary(g => g.Key, g => g.ToList());

            var rows = new List<ExpensesTableRow>(activeCodes.Count);

            foreach (var code in activeCodes)
            {
                decimal budget = 0m;
                decimal budgetRev = 0m;
                decimal actual = 0m;
                bool hasRevision = false;

                if (expensesByCode.TryGetValue(code, out var codeExpenses))
                {
                    foreach (var e in codeExpenses)
                    {
                        budget += e.expense_plan;
                        actual += e.expense_actual;

                        // Look up revision from the pre-fetched dictionary (O(1) instead of per-row DB call)
                        var revValue = revisionDict.TryGetValue(e.expense_id, out var r) ? r : null;
                        if (revValue.HasValue)
                        {
                            budgetRev += revValue.Value;
                            hasRevision = true;
                        }
                        else
                        {
                            budgetRev += e.expense_plan;
                        }
                    }
                }

                var bgtVsRev       = budget    - budgetRev;
                var bgtVsRevPct    = budget    != 0 ? Math.Round(budgetRev / budget    * 100, 0) : 0m;
                var bgtVsAct       = budget    - actual;
                var bgtVsActPct    = budget    != 0 ? Math.Round(actual    / budget    * 100, 0) : 0m;
                var bgtRevVsAct    = budgetRev - actual;
                var bgtRevVsActPct = budgetRev != 0 ? Math.Round(actual    / budgetRev * 100, 0) : 0m;

                rows.Add(new ExpensesTableRow
                {
                    AccountCode        = code,
                    Budget             = budget,
                    BudgetRev          = budgetRev,
                    HasRevision        = hasRevision,
                    BgtVsRev           = bgtVsRev,
                    BgtVsRevPct        = bgtVsRevPct,
                    Actual             = actual,
                    BgtVsAct           = bgtVsAct,
                    BgtVsActPct        = bgtVsActPct,
                    BgtRevVsAct        = bgtRevVsAct,
                    BgtRevVsActPct     = bgtRevVsActPct
                });
            }

            // 4. ดึง AccountName จาก Odoo แบบ batch แล้วแนบมากับ response เลย — หน้า Summary
            // จะได้ไม่ต้องยิง /api/budget/account-descriptions รอบสองแล้วแคชเองใน sessionStorage
            Dictionary<string, (string? name, string? nameTh)> accountNameDict = new();

            try
            {
                accountNameDict = await _glAccountService.GetAccountNamesAsync(activeCodes);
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
                    row.AccountDescription   = account.name   ?? row.AccountCode;
                    row.AccountDescriptionTh = account.nameTh ?? string.Empty;
                }
                else
                {
                    row.AccountDescription   = row.AccountCode;
                    row.AccountDescriptionTh = string.Empty;
                }
            }

            var totalBudget    = rows.Sum(r => r.Budget);
            var totalBudgetRev = rows.Sum(r => r.BudgetRev);
            var totalActual    = rows.Sum(r => r.Actual);

            return new ExpensesTableResponse
            {
                Rows                = rows,
                TotalBudget         = totalBudget,
                TotalBudgetRev      = totalBudgetRev,
                TotalBgtVsRev       = totalBudget    - totalBudgetRev,
                TotalBgtVsRevPct    = totalBudget    != 0 ? Math.Round(totalBudgetRev / totalBudget    * 100, 0) : 0m,
                TotalActual         = totalActual,
                TotalBgtVsAct       = totalBudget    - totalActual,
                TotalBgtVsActPct    = totalBudget    != 0 ? Math.Round(totalActual    / totalBudget    * 100, 0) : 0m,
                TotalBgtRevVsAct    = totalBudgetRev - totalActual,
                TotalBgtRevVsActPct = totalBudgetRev != 0 ? Math.Round(totalActual    / totalBudgetRev * 100, 0) : 0m,
            };
        }
    }
}
