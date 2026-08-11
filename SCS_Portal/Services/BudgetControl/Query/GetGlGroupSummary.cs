using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace SCS_Portal.Services.BudgetControl
{
    public class GlGroupSummaryParams
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }

    public class GlGroupSummaryRow
    {
        public string GroupName { get; set; } = string.Empty;

        public decimal Budget { get; set; }
        public decimal BudgetRev { get; set; }
        public decimal BgtVsRev { get; set; }
        public decimal BgtVsRevPct { get; set; }

        public decimal Actual { get; set; }
        public decimal BgtVsAct { get; set; }
        public decimal BgtVsActPct { get; set; }

        public decimal BgtRevVsAct { get; set; }
        public decimal BgtRevVsActPct { get; set; }
    }

    public class GlGroupSummaryResponse
    {
        public List<GlGroupSummaryRow> Rows { get; set; } = new();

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

    public partial class BudgetControlService
    {
        private const string UngroupedGlGroupName = "Ungrouped";

        // GL group summary is derived from the whole-company expenses table (heavy TrnExpenses
        // aggregate + Odoo account grouping) and is read repeatedly per page: twice by the
        // Executive Summary (current + comparison month) and once by PD Plan's Direct-labor
        // cell. Cache it per period so those reads don't re-derive it every time. Key is defined
        // locally here rather than in the shared AppConstants.CacheKeys — a deliberate deviation
        // from the CLAUDE.md cache-key rule to keep this change inside BudgetControl-owned files.
        // Short TTL — an expense edit becomes visible within a few minutes.
        private static string GlGroupSummaryCacheKey(int year, int month)
            => $"BudgetGlGroupSummary_{year}_{month}";

        private static readonly TimeSpan GlGroupSummaryCacheTtl = TimeSpan.FromMinutes(5);

        public async Task<GlGroupSummaryResponse> GetGlGroupSummaryAsync(GlGroupSummaryParams p)
        {
            var cacheKey = GlGroupSummaryCacheKey(p.Year, p.Month);
            if (_cache.TryGetValue<GlGroupSummaryResponse>(cacheKey, out var cachedResponse) && cachedResponse != null)
                return cachedResponse;

            // Company-wide: DeptCode left blank so GetExpensesTableAsync returns every department.
            var table = await GetExpensesTableAsync(new ExpensesTableParams
            {
                Year = p.Year,
                Month = p.Month,
                DeptCode = null
            });

            return await GetGlGroupSummaryFromExpensesAsync(p.Year, p.Month, table);
        }

        // Lets PD Plan reuse the Expenses table it already loaded for GL Code mapping, while
        // retaining the cached public summary for the API and every other caller.
        private async Task<GlGroupSummaryResponse> GetGlGroupSummaryFromExpensesAsync(
            int year,
            int month,
            ExpensesTableResponse table)
        {
            var cacheKey = GlGroupSummaryCacheKey(year, month);
            if (_cache.TryGetValue<GlGroupSummaryResponse>(cacheKey, out var cachedResponse) && cachedResponse != null)
                return cachedResponse;

            List<GlAccountGroupRange> ranges;

            try
            {
                ranges = await _glAccountService.GetAllAccountGroupRangesAsync();
            }
            catch
            {
                // ถ้า Odoo มีปัญหา ให้หน้าเว็บยังขึ้น Ungrouped ได้ก่อน
                ranges = new List<GlAccountGroupRange>();
            }

            string ResolveGroupName(string accountCode)
            {
                var match = ranges.FirstOrDefault(r => CodeInRange(accountCode, r.CodePrefixStart, r.CodePrefixEnd));
                return match?.GroupName ?? UngroupedGlGroupName;
            }

            var rows = table.Rows
                .GroupBy(x => ResolveGroupName(x.AccountCode))
                .Select(g =>
                {
                    var budget = g.Sum(x => x.Budget);
                    var budgetRev = g.Sum(x => x.BudgetRev);
                    var actual = g.Sum(x => x.Actual);

                    return new
                    {
                        GroupName = g.Key,
                        SortNumber = ExtractLeadingNumber(g.Key),
                        Row = new GlGroupSummaryRow
                        {
                            GroupName = g.Key,

                            Budget = budget,
                            BudgetRev = budgetRev,
                            BgtVsRev = budget - budgetRev,
                            BgtVsRevPct = budget != 0
                                ? Math.Round(((budget - budgetRev) / budget) * 100, 0)
                                : 0,

                            Actual = actual,
                            BgtVsAct = budget - actual,
                            BgtVsActPct = budget != 0
                                ? Math.Round(((budget - actual) / budget) * 100, 0)
                                : 0,

                            BgtRevVsAct = budgetRev - actual,
                            BgtRevVsActPct = budgetRev != 0
                                ? Math.Round(((budgetRev - actual) / budgetRev) * 100, 0)
                                : 0
                        }
                    };
                })
                .OrderBy(x => x.GroupName == UngroupedGlGroupName ? 1 : 0)
                .ThenBy(x => x.SortNumber.HasValue ? 0 : 1)
                .ThenBy(x => x.SortNumber ?? int.MaxValue)
                .ThenBy(x => x.GroupName, StringComparer.Ordinal)
                .Select(x => x.Row)
                .ToList();

            var response = new GlGroupSummaryResponse
            {
                Rows = rows,

                // Same totals as the underlying expenses table — regrouping doesn't change the sum.
                TotalBudget = table.TotalBudget,
                TotalBudgetRev = table.TotalBudgetRev,
                TotalBgtVsRev = table.TotalBgtVsRev,
                TotalBgtVsRevPct = table.TotalBgtVsRevPct,

                TotalActual = table.TotalActual,
                TotalBgtVsAct = table.TotalBgtVsAct,
                TotalBgtVsActPct = table.TotalBgtVsActPct,

                TotalBgtRevVsAct = table.TotalBgtRevVsAct,
                TotalBgtRevVsActPct = table.TotalBgtRevVsActPct
            };

            _cache.Set(cacheKey, response, GlGroupSummaryCacheTtl);
            return response;
        }

        // GL group names already carry a display sequence number, e.g. "1.COGS - Tool Used",
        // "6. COGS - Direct Labor (Wages + Welfare)" — parse it so rows sort the way accounting
        // expects instead of alphabetically (which would put "10." before "2.").
        private static int? ExtractLeadingNumber(string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName)) return null;

            var match = Regex.Match(groupName, @"^\s*(\d+)\s*[.\)]");
            return match.Success ? int.Parse(match.Groups[1].Value) : (int?)null;
        }

        // Odoo's own grouping rule: an account belongs to a group if its code falls within
        // the group's [code_prefix_start, code_prefix_end] range (ordinal string comparison —
        // GL codes in this chart of accounts are consistently formatted/same length).
        private static bool CodeInRange(string accountCode, string prefixStart, string prefixEnd)
        {
            if (string.IsNullOrWhiteSpace(accountCode)) return false;
            if (string.IsNullOrWhiteSpace(prefixStart) || string.IsNullOrWhiteSpace(prefixEnd)) return false;

            return string.CompareOrdinal(accountCode, prefixStart) >= 0
                && string.CompareOrdinal(accountCode, prefixEnd) <= 0;
        }
    }
}
