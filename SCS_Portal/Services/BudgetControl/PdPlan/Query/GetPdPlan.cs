using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Services.BudgetControl.Expenses;
using SCS_Portal.Helpers;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    // ── Request ───────────────────────────────────────────────────────────────
    public class PdPlanParams
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }

    // ── Response shape (mirrors reference_pdplan_data.json) ────────────────────
    public class PdPlanValues
    {
        public double? PlanOrg { get; set; }
        public double? Diff { get; set; }
        public double? DiffPct { get; set; }

        public double?[] W1 { get; set; } = { null, null, null };
        public double?[] W2 { get; set; } = { null, null, null };
        public double?[] W3 { get; set; } = { null, null, null };
        public double?[] W4 { get; set; } = { null, null, null };
        public double?[] M { get; set; } = { null, null, null };

        /// Last month's Month Total [Plan, Actual, %PerPlan] — for the "This Month vs Last
        /// Month" comparison tab only. Actual is populated when a previous period has been synced.
        public double?[] LastM { get; set; } = { null, null, null };

        /// Current persisted comments keyed by "m" for Month Total, "0".."3" for Week 1-4, or
        /// "cmp" for This Month vs Last Month. Each key is its own comment — "cmp" used to be
        /// shown from "m" and is now stored separately (TrnBudgetMonth.budget_month_remark_compare).
        public Dictionary<string, string?> Remarks { get; set; } = new();
    }

    public class PdPlanRow
    {
        public string Label { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Kind { get; set; } = "data";   // data | sub | total | metric | spacer
        public string? Color { get; set; }             // null | "baht" | "ng"
        public int Indent { get; set; }
        public int R { get; set; }
        // The budget_item_id that owns this row for Active/Inactive purposes — the row itself
        // if it carries a Label, or the nearest preceding labeled row's item if this is one of
        // its blank-label detail rows (e.g. the Baht/Price rows under a Pcs total). Reset to
        // null at every spacer so a group never bleeds into the next one. Null means the row is
        // never hidden by an Active/Inactive toggle.
        public int? ParentItemId { get; set; }
        public bool CanEdit { get; set; }
        public bool ActualCanEdit { get; set; }
        public PdPlanValues Values { get; set; } = new();
    }

    public class PdPlanSection
    {
        public int CategoryId { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public bool CanEdit { get; set; }
        public List<PdPlanRow> Rows { get; set; } = new();
    }

    public class PdPlanWeek
    {
        public string Key { get; set; } = string.Empty;   // "0".."3" | "m"
        public string Label { get; set; } = string.Empty;
        public string Range { get; set; } = string.Empty;
    }

    public class PdPlanResponse
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;   // e.g. "Jun 2026"
        public string LastMonthLabel { get; set; } = string.Empty;   // e.g. "May 2026" — for the comparison tab
        public string ActualsSyncedAt { get; set; } = string.Empty;
        public List<PdPlanWeek> Weeks { get; set; } = new();

        /// The four Accounting-defined week ranges — drives the date chips and prefills the
        /// "Set Weeks" modal. Unconfigured weeks come back with null dates and an empty Label.
        public List<BudgetWeekConfigDto> WeekConfigs { get; set; } = new();
        public List<PdPlanSection> Sections { get; set; } = new();

        /// Rows whose ExpenseGlGroup/ExpenseGlAccountCode mapping didn't fully resolve against
        /// live Odoo/Expense Summary data this load — a mapping typo or an Odoo-side rename, not a
        /// genuine zero. Shown to Accounting so a bad mapping is caught instead of silently zeroed.
        public List<string> UnresolvedMappingWarnings { get; set; } = new();

        /// True once the period has been closed through Freeze. Drives the header badge and
        /// hides Sync/edit triggers — the server-side guards in SyncPdPlanActualAsync and
        /// SavePdPlanAsync are what actually enforce it.
        public bool IsFrozen { get; set; }
    }

    public partial class PdPlanService
    {
        public async Task<PdPlanResponse> GetPdPlanAsync(PdPlanParams p, string employeeId, bool canEditAllDepts = false)
        {
            var year = p.Year > 0 ? p.Year : DateTime.Now.Year;
            var month = p.Month is >= 1 and <= 12 ? p.Month : DateTime.Now.Month;

            var monthName = new DateTime(year, month, 1).ToString("MMM", CultureInfo.InvariantCulture);

            var lastMonthDate = new DateTime(year, month, 1).AddMonths(-1);
            var lastYear = lastMonthDate.Year;
            var lastMonth = lastMonthDate.Month;
            var lastMonthLabel = lastMonthDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);

            // Week ranges are Accounting-owned (the "Set Weeks" dialog) — a week that hasn't been
            // configured yet simply shows no date range, rather than a guessed 1–7 / 8–14 / … span.
            var weekConfigs = await GetBudgetWeekConfigsAsync(year, month);

            var weeks = weekConfigs
                .Select(c => new PdPlanWeek
                {
                    Key   = (c.WeekNo - 1).ToString(),   // "0".."3"
                    Label = $"Week {c.WeekNo}",
                    Range = c.Label
                })
                .ToList();

            weeks.Add(new PdPlanWeek { Key = "m", Label = "Month Total", Range = $"{monthName} {year}" });
            weeks.Add(new PdPlanWeek { Key = "cmp", Label = "This Month vs Last Month", Range = $"{lastMonthLabel} vs {monthName} {year}" });

            // BuildSectionsFromDb filters active-only internally (activeOnly: true below) — it
            // needs every category/item, not just active ones, so an Inactive item's spacer
            // count can still roll forward onto the next visible item. See its own comment.
            var dbCategories = await _s1context.MasBudgetCategory
                .OrderBy(c => c.budget_category_displayorder)
                .ThenBy(c => c.budget_category_id)
                .ToListAsync();

            var dbItems = await _s1context.MasBudgetItem
                .OrderBy(i => i.budget_category_id)
                .ThenBy(i => i.budget_item_displayorder)
                .ToListAsync();

            var rowConfigsByItemId = await GetPdPlanRowConfigsAsync(dbItems);

            var itemEditDepartments = await GetPdPlanItemEditDepartmentsAsync();

            var (personDeptCode, _, _) = await _scope.GetPersonDeptCodeAsync(employeeId);
            var normalizedDeptCode = DeptCodeHelper.Strip(personDeptCode);

            var itemIds = dbItems.Select(i => i.budget_item_id).ToList();
            var valuesByRow = await BuildPdPlanValuesAsync(itemIds, year, month);
            // GL Group and GL Code mappings use the same whole-company Expenses result. Load it
            // once for this PD Plan request, then use it for both mapping paths.
            var expenseSummary = await _expenses.GetExpensesTableAsync(new ExpensesTableParams
            {
                Year = year,
                Month = month,
                DeptCode = null
            });
            var glSummary = await _expenses.GetGlGroupSummaryFromExpensesAsync(year, month, expenseSummary);
            var knownGlGroupNames = (await _glAccountService.GetAllAccountGroupRangesAsync())
                .Select(r => NormalizePdPlanGlGroupName(r.GroupName))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var glGroupWarnings = ApplyPdPlanExpenseGlGroupMappings(valuesByRow, dbItems, rowConfigsByItemId, glSummary, knownGlGroupNames);

            var knownAccountCodes = (await _s1context.MasMapGlDept
                    .AsNoTracking()
                    .Where(m => m.map_gl_dept_isactive)
                    .Select(m => m.account_code)
                    .Distinct()
                    .ToListAsync())
                .Select(NormalizePdPlanAccountCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var accountCodeWarnings = ApplyPdPlanExpenseAccountCodeMappings(valuesByRow, dbItems, rowConfigsByItemId, expenseSummary, knownAccountCodes);
            var duplicateAccountCodeWarnings = FindDuplicateAccountCodeMappings(dbItems, rowConfigsByItemId);
            await ApplyLastMonthPlanAsync(valuesByRow, itemIds, lastYear, lastMonth);

            // Category 5's figures live in TrnExpense and are resolved per request, so unlike every
            // other category it has no TrnBudgetMonth rows for ApplyLastMonthPlanAsync to read back
            // — the comparison tab would show nothing for it. Load last month's expenses and fill
            // LastM directly. Must run AFTER ApplyLastMonthPlanAsync, which replaces LastM whole.
            // Warnings are discarded here: they would repeat the current-month pass verbatim.
            var lastExpenseSummary = await _expenses.GetExpensesTableAsync(new ExpensesTableParams
            {
                Year = lastYear,
                Month = lastMonth,
                DeptCode = null
            });
            var lastGlSummary = await _expenses.GetGlGroupSummaryFromExpensesAsync(lastYear, lastMonth, lastExpenseSummary);

            ApplyPdPlanExpenseGlGroupMappings(
                valuesByRow, dbItems, rowConfigsByItemId, lastGlSummary, knownGlGroupNames, forLastMonth: true);
            ApplyPdPlanExpenseAccountCodeMappings(
                valuesByRow, dbItems, rowConfigsByItemId, lastExpenseSummary, knownAccountCodes, forLastMonth: true);

            var response = new PdPlanResponse
            {
                Year = year,
                Month = month,
                PeriodLabel = $"{monthName} {year}",
                LastMonthLabel = lastMonthLabel,
                ActualsSyncedAt = await GetPdPlanActualsSyncedAtAsync(year, month),
                Weeks = weeks,
                WeekConfigs = weekConfigs,
                Sections = BuildSectionsFromDb(dbCategories, dbItems, rowConfigsByItemId, activeOnly: true, valuesByRow, normalizedDeptCode, itemEditDepartments, canEditAllDepts),
                UnresolvedMappingWarnings = glGroupWarnings.Concat(accountCodeWarnings).Concat(duplicateAccountCodeWarnings).ToList(),
                IsFrozen = await IsBudgetMonthFrozenAsync(year, month),
            };

            return response;
        }

        // Real stamp behind the header's "Actuals synced from Odoo · …" label: the newest
        // modified_date among the month's week rows that actually carry a synced figure
        // (budget_week_actual — SyncPdPlanActualAsync writes that column and stamps the row
        // on every run; hand-keyed corrections go to budget_week_actual_override instead).
        // Empty when the month has never been synced, so the label can say so rather than
        // claim a sync that never happened — it used to be DateTime.Now, which made every
        // page load read as a fresh sync and hid a sync that silently did nothing.
        //
        // A row synced first and then hand-corrected reports the correction's timestamp;
        // pinning the sync time exactly would need its own column on TrnBudgetWeek.
        private async Task<string> GetPdPlanActualsSyncedAtAsync(int year, int month)
        {
            var lastSynced = await (from w in _s1context.TrnBudgetWeek.AsNoTracking()
                                    join m in _s1context.TrnBudgetMonth.AsNoTracking()
                                         on w.budget_month_id equals m.budget_month_id
                                    where m.budget_year == year
                                       && m.budget_month_no == month
                                       && m.budget_month_isactive
                                       && w.budget_week_isactive
                                       && w.budget_week_actual != null
                                    select w.modified_date)
                                   .MaxAsync();

            return lastSynced.HasValue
                ? lastSynced.Value.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture)
                : string.Empty;
        }

        // Plan figures per worksheet row, keyed by (budget_item_id, budget_item_row_r) — each
        // row of a multi-row item (e.g. a Pcs main row plus its blank-label Baht/Price
        // sub-rows) has its own TrnBudgetMonth row and therefore its own figures, never shared.
        // "Before Revised" (PlanOrg) is the plain TrnBudgetMonth plan — set once, never touched
        // by ordinary Plan saves — while the "current" Plan shown per tab (M / W1-4) comes from
        // each row's current TrnBudgetMonthVersion/TrnBudgetWeekVersion, which SavePdPlanAsync
        // keeps current. Diff/DiffPct compare the month's current Plan against that same
        // baseline and, like the client, don't vary by tab.
        private async Task<Dictionary<(int ItemId, int RowR), PdPlanValues>> BuildPdPlanValuesAsync(List<int> itemIds, int year, int month)
        {
            var months = await _s1context.TrnBudgetMonth.AsNoTracking()
                .Where(m => itemIds.Contains(m.budget_item_id)
                         && m.budget_year == year
                         && m.budget_month_no == month
                         && m.budget_month_isactive)
                .ToListAsync();

            var monthIds = months.Select(m => m.budget_month_id).ToList();

            var monthVersionByMonthId = await _s1context.TrnBudgetMonthVersion.AsNoTracking()
                .Where(v => monthIds.Contains(v.budget_month_id) && v.budget_month_version_iscurrent)
                .ToDictionaryAsync(v => v.budget_month_id);

            var weeks = await _s1context.TrnBudgetWeek.AsNoTracking()
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            var weekIds = weeks.Select(w => w.budget_week_id).ToList();

            var weekVersionByWeekId = await _s1context.TrnBudgetWeekVersion.AsNoTracking()
                .Where(v => weekIds.Contains(v.budget_week_id) && v.budget_week_version_iscurrent)
                .ToDictionaryAsync(v => v.budget_week_id);

            var result = new Dictionary<(int ItemId, int RowR), PdPlanValues>();

            foreach (var m in months)
            {
                var planOrg = (double?)m.budget_month_plan;
                var currentMonthVersion = monthVersionByMonthId.TryGetValue(m.budget_month_id, out var mv)
                    ? mv
                    : null;
                double? monthCurrentPlan = currentMonthVersion == null
                    ? null
                    : (double?)currentMonthVersion.budget_month_version_plan;

                var values = new PdPlanValues
                {
                    PlanOrg = planOrg,
                    M = new double?[]
                    {
                        monthCurrentPlan,
                        m.budget_month_actual.HasValue ? (double?)m.budget_month_actual.Value : null,
                        null
                    },
                };
                if (currentMonthVersion != null)
                    values.Remarks["m"] = currentMonthVersion.budget_month_version_remark;
                // The comparison comment hangs off the month row itself, not the plan revision.
                values.Remarks["cmp"] = m.budget_month_remark_compare;

                if (planOrg != null && monthCurrentPlan != null)
                {
                    values.Diff = monthCurrentPlan - planOrg;
                    values.DiffPct = planOrg != 0 ? values.Diff / planOrg : null;
                }

                foreach (var w in weeks.Where(w => w.budget_month_id == m.budget_month_id))
                {
                    var currentWeekVersion = weekVersionByWeekId.TryGetValue(w.budget_week_id, out var wv)
                        ? wv
                        : null;
                    double? weekCurrentPlan = currentWeekVersion == null
                        ? null
                        : (double?)currentWeekVersion.budget_week_version_plan;
                    var arr = new double?[]
                    {
                        weekCurrentPlan,
                        (w.budget_week_actual_override ?? w.budget_week_actual).HasValue
                            ? (double?)(w.budget_week_actual_override ?? w.budget_week_actual)!.Value
                            : null,
                        null
                    };
                    if (currentWeekVersion != null)
                        values.Remarks[(w.budget_week_no - 1).ToString()] = currentWeekVersion.budget_week_version_remark;
                    switch (w.budget_week_no)
                    {
                        case 1: values.W1 = arr; break;
                        case 2: values.W2 = arr; break;
                        case 3: values.W3 = arr; break;
                        case 4: values.W4 = arr; break;
                    }
                }

                result[(m.budget_item_id, m.budget_item_row_r)] = values;
            }

            return result;
        }

        // Fills in LastM (last month's Month Total [Plan, Actual]) for the "This Month vs Last
        // Month" comparison tab — Plan from that month's current version, Actual from the same
        // TrnBudgetMonth.budget_month_actual column this month's M reads, so the comparison tab
        // and its KPI cards can pair Actual against Actual. Mutates valuesByRow in place, adding
        // an entry for any (item, row) that had a plan last month but not this month.
        private async Task ApplyLastMonthPlanAsync(Dictionary<(int ItemId, int RowR), PdPlanValues> valuesByRow, List<int> itemIds, int lastYear, int lastMonth)
        {
            var lastMonths = await _s1context.TrnBudgetMonth.AsNoTracking()
                .Where(m => itemIds.Contains(m.budget_item_id)
                         && m.budget_year == lastYear
                         && m.budget_month_no == lastMonth
                         && m.budget_month_isactive)
                .ToListAsync();

            if (lastMonths.Count == 0) return;

            var lastMonthIds = lastMonths.Select(m => m.budget_month_id).ToList();

            var lastMonthVersionByMonthId = await _s1context.TrnBudgetMonthVersion.AsNoTracking()
                .Where(v => lastMonthIds.Contains(v.budget_month_id) && v.budget_month_version_iscurrent)
                .ToDictionaryAsync(v => v.budget_month_id);

            foreach (var m in lastMonths)
            {
                double? lastPlan = lastMonthVersionByMonthId.TryGetValue(m.budget_month_id, out var mv)
                    ? (double?)mv.budget_month_version_plan
                    : null;

                var key = (m.budget_item_id, m.budget_item_row_r);
                if (!valuesByRow.TryGetValue(key, out var values))
                {
                    values = new PdPlanValues();
                    valuesByRow[key] = values;
                }

                double? lastActual = m.budget_month_actual.HasValue ? (double?)m.budget_month_actual.Value : null;

                values.LastM = new double?[] { lastPlan, lastActual, null };
            }
        }

        // Expense Summary has already grouped TrnExpense by the configured GL group. Each
        // mapped MasBudgetItemRow points to one or more group names, so this method can feed
        // the same monthly Actual and BudgetRev values to every confirmed 5.2 item without
        // adding another Odoo call or hardcoding item names here.
        private static List<string> ApplyPdPlanExpenseGlGroupMappings(
            Dictionary<(int ItemId, int RowR), PdPlanValues> valuesByRow,
            List<MasBudgetItemModel> items,
            IReadOnlyDictionary<int, List<BudgetItemRowConfig>> rowConfigsByItemId,
            GlGroupSummaryResponse glSummary,
            IReadOnlySet<string> knownGlGroupNames,
            bool forLastMonth = false)
        {
            var warnings = new List<string>();
            var groupsByName = glSummary.Rows
                .GroupBy(row => NormalizePdPlanGlGroupName(row.GroupName))
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (!rowConfigsByItemId.TryGetValue(item.budget_item_id, out var rows))
                    continue;

                for (var index = 0; index < rows.Count; index++)
                {
                    var row = rows[index];
                    if (row.IsCalculated ||
                        !string.Equals(row.ActualSourceType?.Trim(), PdPlanActualSourceType.ExpenseGlGroup, StringComparison.OrdinalIgnoreCase) ||
                        row.MappingCodes.Count == 0 ||
                        !string.Equals(row.Unit.Trim(), "Baht", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var mappedGroups = row.MappingCodes
                        .Select(g => (Original: g, Normalized: NormalizePdPlanGlGroupName(g)))
                        .GroupBy(pair => pair.Normalized, StringComparer.OrdinalIgnoreCase)
                        .Select(g => g.First())
                        .ToList();
                    var unresolved = mappedGroups.Where(pair => !knownGlGroupNames.Contains(pair.Normalized)).ToList();
                    if (mappedGroups.Count == 0 || unresolved.Count > 0)
                    {
                        if (unresolved.Count > 0)
                        {
                            warnings.Add($"{item.budget_item_name}: GL group not found in Odoo — " +
                                string.Join(", ", unresolved.Select(p => $"\"{p.Original}\"")));
                        }
                        continue;
                    }

                    // Existence in Odoo is confirmed; a group with zero activity this period
                    // legitimately contributes zero rather than being treated as unresolved.
                    var budgetRev = mappedGroups.Sum(pair => groupsByName.TryGetValue(pair.Normalized, out var g) ? g.BudgetRev : 0m);
                    var actual = mappedGroups.Sum(pair => groupsByName.TryGetValue(pair.Normalized, out var g) ? g.Actual : 0m);
                    var rowR = row.R ?? (item.budget_item_id * 100 + index);
                    if (!valuesByRow.TryGetValue((item.budget_item_id, rowR), out var values))
                    {
                        values = new PdPlanValues();
                        valuesByRow[(item.budget_item_id, rowR)] = values;
                    }

                    // The comparison tab reads LastM. Category 5 has no TrnBudgetMonth rows to
                    // read back — its figures live in TrnExpense and are resolved per request —
                    // so the last-month pass fills that slot here instead.
                    var target = forLastMonth ? values.LastM : values.M;
                    target[0] = (double)budgetRev;
                    target[1] = (double)actual;
                }
            }

            return warnings;
        }

        private static string NormalizePdPlanGlGroupName(string value) =>
            string.Concat(value.Where(c => !char.IsWhiteSpace(c))).ToLowerInvariant();

        // Account-code PDPlan rows use the existing Expense Summary detail rows. Missing
        // accounts in a configured list contribute zero; any matching account row is enough
        // to populate the mapped PDPlan row. Other Expenses is intentionally not mapped yet.
        private static List<string> ApplyPdPlanExpenseAccountCodeMappings(
            Dictionary<(int ItemId, int RowR), PdPlanValues> valuesByRow,
            List<MasBudgetItemModel> items,
            IReadOnlyDictionary<int, List<BudgetItemRowConfig>> rowConfigsByItemId,
            ExpensesTableResponse expenseSummary,
            IReadOnlySet<string> knownAccountCodes,
            bool forLastMonth = false)
        {
            var warnings = new List<string>();
            var accountsByCode = expenseSummary.Rows
                .Where(row => !string.IsNullOrWhiteSpace(row.AccountCode))
                .GroupBy(row => NormalizePdPlanAccountCode(row.AccountCode))
                .ToDictionary(
                    group => group.Key,
                    group => new
                    {
                        BudgetRev = group.Sum(row => row.BudgetRev),
                        Actual = group.Sum(row => row.Actual)
                    },
                    StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (!rowConfigsByItemId.TryGetValue(item.budget_item_id, out var rows))
                    continue;

                for (var index = 0; index < rows.Count; index++)
                {
                    var row = rows[index];
                    if (row.IsCalculated ||
                        !string.Equals(row.ActualSourceType?.Trim(), PdPlanActualSourceType.ExpenseGlAccountCode, StringComparison.OrdinalIgnoreCase) ||
                        row.MappingCodes.Count == 0 ||
                        !string.Equals(row.Unit.Trim(), "Baht", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var mappedCodes = row.MappingCodes
                        .Select(c => (Original: c, Normalized: NormalizePdPlanAccountCode(c)))
                        .GroupBy(pair => pair.Normalized, StringComparer.OrdinalIgnoreCase)
                        .Select(g => g.First())
                        .ToList();

                    var unknown = mappedCodes.Where(pair => !knownAccountCodes.Contains(pair.Normalized)).ToList();
                    if (unknown.Count > 0)
                    {
                        warnings.Add($"{item.budget_item_name}: account code not found in Expense Summary — " +
                            string.Join(", ", unknown.Select(p => $"\"{p.Original}\"")));
                    }

                    var matchedCodes = mappedCodes
                        .Where(pair => accountsByCode.ContainsKey(pair.Normalized))
                        .Select(pair => pair.Normalized)
                        .ToList();
                    if (matchedCodes.Count == 0)
                        continue;

                    var budgetRev = matchedCodes.Sum(code => accountsByCode[code].BudgetRev);
                    var actual = matchedCodes.Sum(code => accountsByCode[code].Actual);
                    var rowR = row.R ?? (item.budget_item_id * 100 + index);
                    if (!valuesByRow.TryGetValue((item.budget_item_id, rowR), out var values))
                    {
                        values = new PdPlanValues();
                        valuesByRow[(item.budget_item_id, rowR)] = values;
                    }

                    // The comparison tab reads LastM. Category 5 has no TrnBudgetMonth rows to
                    // read back — its figures live in TrnExpense and are resolved per request —
                    // so the last-month pass fills that slot here instead.
                    var target = forLastMonth ? values.LastM : values.M;
                    target[0] = (double)budgetRev;
                    target[1] = (double)actual;
                }
            }

            return warnings;
        }

        // Catches an account code assigned to more than one PDPlan item — e.g. a code meant for
        // "Machine Part" also left in "Other Expenses" — which would otherwise double-count that
        // code's Actual/BudgetRev into two different rows. Checks the mapping configuration itself,
        // independent of any period's live data.
        private static List<string> FindDuplicateAccountCodeMappings(
            List<MasBudgetItemModel> items,
            IReadOnlyDictionary<int, List<BudgetItemRowConfig>> rowConfigsByItemId)
        {
            var warnings = new List<string>();
            var itemsByCode = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (!rowConfigsByItemId.TryGetValue(item.budget_item_id, out var rows))
                    continue;

                foreach (var row in rows)
                {
                    if (row.IsCalculated ||
                        !string.Equals(row.ActualSourceType?.Trim(), PdPlanActualSourceType.ExpenseGlAccountCode, StringComparison.OrdinalIgnoreCase) ||
                        row.MappingCodes.Count == 0)
                        continue;

                    foreach (var code in row.MappingCodes
                                 .Select(NormalizePdPlanAccountCode)
                                 .Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (!itemsByCode.TryGetValue(code, out var owners))
                        {
                            owners = new List<string>();
                            itemsByCode[code] = owners;
                        }
                        if (!owners.Contains(item.budget_item_name))
                            owners.Add(item.budget_item_name);
                    }
                }
            }

            foreach (var (code, owners) in itemsByCode)
            {
                if (owners.Count > 1)
                {
                    warnings.Add($"Account code \"{code}\" is mapped to multiple items: " +
                        $"{string.Join(", ", owners)} — remove the duplicate.");
                }
            }

            return warnings;
        }

        private static string NormalizePdPlanAccountCode(string value) =>
            new string((value ?? string.Empty).Where(char.IsLetterOrDigit).ToArray());

        // Builds every PD Plan section purely from MasBudgetCategory/MasBudgetItem —
        // budget_item_rows (Unit/Kind/Color/Indent/R per row) and budget_item_spacer_after
        // drive the whole worksheet layout uniformly, no hardcoded row list anywhere.
        //
        // Always takes every category/item and filters internally via activeOnly, rather than
        // relying on the caller to pre-filter — because a spacer is positional/unconditional,
        // independent of any item's active state. When activeOnly is true and an item is
        // Inactive, its spacer count doesn't just vanish — it rolls forward
        // (pendingSpacers) onto the next *visible* item in the category, or flushes at the
        // category's end if none follows. That reproduces the old behaviour where, say, an
        // entire block of Inactive items sandwiched between two hardcoded spacers still leaves
        // both spacers on screen once the block is filtered out.
        //
        // R (dataset.r on the frontend) is load-bearing for real data rows — the KPI strip, the
        // live % Plan recompute, and now Plan storage itself (TrnBudgetMonth.budget_item_row_r)
        // all look rows up by exact R — so a row's stored R (non-null) is always reused
        // verbatim, never regenerated. A row with no stored R gets `item_id*100 + row-index`
        // instead of a shared counter, so it resolves to the exact same R on every request
        // (stable enough to key Plan storage by, without needing a one-off DB backfill) —
        // distinct from spacer rows, whose R is purely a render artifact never looked up
        // anywhere, so they draw from a separate range (nextR) that can't collide with it.
        // Category 4 ("Beginning raw material" → "Add: …" → "Less: …" → "Ending materials")
        // and every Category 6 Tool block ("Beginning Tool" → "Add: …" → "Less: …" →
        // "Ending Tool…") establish the sheet's one consistent naming convention for a stock
        // rollforward line — indent one level, regardless of Kind (data or metric). New items
        // matching this naming get the same treatment automatically, so nobody has to remember
        // to patch budget_item_rows by hand every time one is added (as Category 4's "Inventory
        // WIP/FG" block — Stock Beginning/Add : Purchase FG/…/Ending Inventory — had to be,
        // since it used the same convention but was never configured to match it).
        private static bool IsStockRollforwardLine(string itemName)
        {
            var name = itemName.TrimStart();
            return name.StartsWith("Beginning", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Ending", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Add:", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Add :", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Add/Less:", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Less:", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Less :", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<Dictionary<int, HashSet<string>>> GetPdPlanItemEditDepartmentsAsync()
        {
            var mappings = await _s1context.MasBudgetItemEditDept
                .AsNoTracking()
                .Where(m => m.budget_item_edit_dept_isactive)
                .ToListAsync();

            return mappings
                .Where(m => !string.IsNullOrWhiteSpace(m.budget_item_edit_dept_code))
                .GroupBy(m => m.budget_item_id)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(m => m.budget_item_edit_dept_code.Trim())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase));
        }

        // MasBudgetItemRow is the source of truth for worksheet row layout. The legacy JSON column
        // remains write-synchronized temporarily for rollback, but is no longer read here.
        private async Task<Dictionary<int, List<BudgetItemRowConfig>>> GetPdPlanRowConfigsAsync(
            List<MasBudgetItemModel> items)
        {
            var itemIds = items.Select(i => i.budget_item_id).ToHashSet();

            var normalizedRows = await _s1context.MasBudgetItemRow
                .AsNoTracking()
                .Where(r => itemIds.Contains(r.budget_item_id) && r.budget_item_row_isactive)
                .OrderBy(r => r.budget_item_id)
                .ThenBy(r => r.budget_item_row_order)
                .ThenBy(r => r.budget_item_row_id)
                .ToListAsync();

            var rowIds = normalizedRows.Select(r => r.budget_item_row_id).ToList();
            var mappingCodesByRowId = (await _s1context.MasBudgetItemRowMapping
                    .AsNoTracking()
                    .Where(m => rowIds.Contains(m.budget_item_row_id))
                    .ToListAsync())
                .GroupBy(m => m.budget_item_row_id)
                .ToDictionary(g => g.Key, g => g.Select(m => m.mapping_code).ToList());

            var rowsByItemId = normalizedRows
                .GroupBy(r => r.budget_item_id)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(r => new BudgetItemRowConfig
                    {
                        Unit = r.budget_item_unit,
                        RowId = r.budget_item_row_id,
                        Kind = r.budget_item_kind,
                        Color = r.budget_item_color,
                        Indent = r.budget_item_indent,
                        R = r.budget_item_row_r,
                        ActualSourceType = r.actual_source_type,
                        MappingCodes = mappingCodesByRowId.GetValueOrDefault(r.budget_item_row_id, new List<string>()),
                        IsCalculated = r.budget_item_iscalculated
                    }).ToList());

            foreach (var item in items)
            {
                if (!rowsByItemId.ContainsKey(item.budget_item_id))
                    rowsByItemId[item.budget_item_id] = new List<BudgetItemRowConfig>();
            }

            return rowsByItemId;
        }

        private static List<PdPlanSection> BuildSectionsFromDb(
            List<MasBudgetCategoryModel> categories,
            List<MasBudgetItemModel> items,
            IReadOnlyDictionary<int, List<BudgetItemRowConfig>> rowConfigsByItemId,
            bool activeOnly,
            Dictionary<(int ItemId, int RowR), PdPlanValues>? valuesByRow = null,
            string normalizedDeptCode = "",
            IReadOnlyDictionary<int, HashSet<string>>? itemEditDepartments = null,
            bool canEditAllDepts = false)
        {
            var itemsByCategory = items
                .GroupBy(i => i.budget_category_id)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderBy(i => i.budget_item_displayorder ?? int.MaxValue).ThenBy(i => i.budget_item_id).ToList());

            var nextR = 10_000_000;

            return categories
                .Where(c => !activeOnly || c.budget_category_isactive)
                .OrderBy(c => c.budget_category_displayorder ?? int.MaxValue)
                .ThenBy(c => c.budget_category_id)
                .Select(category =>
                {
                    var section = new PdPlanSection
                    {
                        CategoryId = category.budget_category_id,
                        Id = $"category-{category.budget_category_id}",
                        Title = category.budget_category_name,
                        CanEdit = false,
                        Rows = new()
                    };

                    if (!itemsByCategory.TryGetValue(category.budget_category_id, out var categoryItems))
                        return section;

                    // Every item's own trailing spacer count is deferred into pendingSpacers
                    // rather than emitted immediately: a spacer's real position is *between*
                    // the item that owns it and whatever item follows, so it can only be
                    // flushed once we know what that next VISIBLE item actually is (there may
                    // be several invisible items — each contributing their own spacer count —
                    // in between). Flushing happens right before that next visible item's own
                    // rows, or at the category's end if none follows.
                    var pendingSpacers = 0;

                    foreach (var item in categoryItems)
                    {
                        if (activeOnly && !item.budget_item_isactive)
                        {
                            pendingSpacers += item.budget_item_spacer_after ?? 0;
                            continue;
                        }

                        for (var s = 0; s < pendingSpacers; s++)
                            section.Rows.Add(new PdPlanRow { Kind = "spacer", ParentItemId = null, R = nextR++, Values = new() });
                        pendingSpacers = 0;

                        var rows = rowConfigsByItemId.TryGetValue(item.budget_item_id, out var normalizedRows)
                            ? normalizedRows
                            : new List<BudgetItemRowConfig>();
                        if (rows.Count == 0) rows.Add(new BudgetItemRowConfig { Unit = "", Kind = "data" });
                        var itemCanEdit = CanEditPdPlanItem(item, category, normalizedDeptCode, itemEditDepartments, canEditAllDepts);
                        section.CanEdit |= itemCanEdit;

                        for (var i = 0; i < rows.Count; i++)
                        {
                            var rowConfig = rows[i];
                            var r = rowConfig.R ?? (item.budget_item_id * 100 + i);
                            var indent = (i == 0 && IsStockRollforwardLine(item.budget_item_name)) ? 1 : rowConfig.Indent;
                            var rowValues = valuesByRow != null && valuesByRow.TryGetValue((item.budget_item_id, r), out var v) ? v : new PdPlanValues();
                            section.Rows.Add(new PdPlanRow
                            {
                                Label = i == 0 ? item.budget_item_name : "",
                                ParentItemId = item.budget_item_id,
                                Unit = rowConfig.Unit,
                                Kind = rowConfig.Kind,
                                Color = rowConfig.Color,
                                Indent = indent,
                                R = r,
                                CanEdit = itemCanEdit,
                                ActualCanEdit = itemCanEdit,
                                Values = rowValues
                            });
                        }

                        pendingSpacers += item.budget_item_spacer_after ?? 0;
                    }

                    for (var s = 0; s < pendingSpacers; s++)
                        section.Rows.Add(new PdPlanRow { Kind = "spacer", ParentItemId = null, R = nextR++, Values = new() });

                    return section;
                })
                .ToList();
        }

        private static bool CanEditPdPlanItem(
            MasBudgetItemModel item,
            MasBudgetCategoryModel category,
            string normalizedDeptCode,
            IReadOnlyDictionary<int, HashSet<string>>? itemEditDepartments = null,
            bool canEditAllDepts = false)
        {
            // BudgetControl.PdAll — support/admin override over the per-category and per-item
            // edit-department assignment. Freeze stays on AFAuth, so this can correct data but
            // cannot reopen a closed month.
            if (canEditAllDepts)
                return true;

            if (string.Equals(normalizedDeptCode, "AF", StringComparison.OrdinalIgnoreCase))
                return true;

            if (itemEditDepartments != null &&
                itemEditDepartments.TryGetValue(item.budget_item_id, out var allowedDepartments))
                return allowedDepartments.Contains(normalizedDeptCode);

            var ownerDeptCode = category.budget_category_edit_dept_code;

            return !string.IsNullOrWhiteSpace(ownerDeptCode)
                   && string.Equals(ownerDeptCode.Trim(), normalizedDeptCode, StringComparison.OrdinalIgnoreCase);
        }
    }
}
