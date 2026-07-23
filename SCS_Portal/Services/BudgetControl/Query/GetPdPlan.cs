using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Helpers;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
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

        /// Current persisted comments keyed by "m" for Month Total or "0".."3" for Week 1-4.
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
    }

    public partial class BudgetControlService
    {
        public async Task<PdPlanResponse> GetPdPlanAsync(PdPlanParams p, string employeeId)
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

            var itemEditDepartments = await GetPdPlanItemEditDepartmentsAsync();

            var (personDeptCode, _, _) = await GetPersonDeptCodeAsync(employeeId);
            var normalizedDeptCode = DeptCodeHelper.Strip(personDeptCode);

            var itemIds = dbItems.Select(i => i.budget_item_id).ToList();
            var valuesByRow = await BuildPdPlanValuesAsync(itemIds, year, month);
            var glSummary = await GetGlGroupSummaryAsync(new GlGroupSummaryParams
            {
                Year = year,
                Month = month
            });
            ApplyPdPlanDirectLaborActual(valuesByRow, dbCategories, dbItems, glSummary);
            ApplyPdPlanDirectLaborBudgetRev(valuesByRow, dbCategories, dbItems, glSummary);
            await ApplyLastMonthPlanAsync(valuesByRow, itemIds, lastYear, lastMonth);

            var response = new PdPlanResponse
            {
                Year = year,
                Month = month,
                PeriodLabel = $"{monthName} {year}",
                LastMonthLabel = lastMonthLabel,
                ActualsSyncedAt = DateTime.Now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
                Weeks = weeks,
                WeekConfigs = weekConfigs,
                Sections = BuildSectionsFromDb(dbCategories, dbItems, activeOnly: true, valuesByRow, normalizedDeptCode, itemEditDepartments),
            };

            var otActual = await GetOtActualForPdPlanAsync(year, month);
            ApplyOtActualToSection5(response.Sections, dbItems, otActual);

            return response;
        }

        // Bare "OT" item (5.3 Sale & Admin expenses) gets its Actual from the OT module instead
        // of TrnBudgetMonth. Direct labor-OT/Indirect labor-OT (5.2) aren't covered — splitting by
        // labor type needs a GL-group mapping that doesn't exist yet — those stay manual for now.
        // "OT" is a single-row item (no Kgs/Baht siblings), so only the i==0 labeled row needs a value.
        private static void ApplyOtActualToSection5(List<PdPlanSection> sections, List<MasBudgetItemModel> dbItems, OtActualBucket otActual)
        {
            static void SetActual(double?[] triple, decimal? actual) => triple[1] = actual.HasValue ? (double?)actual.Value : null;

            var otItemId = dbItems.FirstOrDefault(i => i.budget_category_id == 5 && i.budget_item_name == "OT")?.budget_item_id;
            if (otItemId == null) return;

            foreach (var row in sections.SelectMany(s => s.Rows).Where(r => r.ParentItemId == otItemId))
            {
                SetActual(row.Values.W1, otActual.W1);
                SetActual(row.Values.W2, otActual.W2);
                SetActual(row.Values.W3, otActual.W3);
                SetActual(row.Values.W4, otActual.W4);
                SetActual(row.Values.M, otActual.M);
            }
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
                        w.budget_week_actual.HasValue ? (double?)w.budget_week_actual.Value : null,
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

        // Fills in LastM (last month's Month Total Plan) for the "This Month vs Last Month"
        // comparison tab. Only Plan is sourced — Actual has no data source anywhere yet, so it
        // stays null when no prior-period actual has been synced. Mutates valuesByRow in
        // place, adding an entry for any (item, row) that had a plan last month but not this month.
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

                values.LastM = new double?[] { lastPlan, null, null };
            }
        }

        // Category 5.2 Direct labor is the first PD Plan Actual mapping. The Odoo group
        // contains multiple GL accounts; GetGlGroupSummaryAsync has already summed those
        // accounts from TrnExpenses.expense_actual. Only the monthly Actual cell is filled;
        // saved Plan values and all other Actual cells remain unchanged.
        private static void ApplyPdPlanDirectLaborActual(
            Dictionary<(int ItemId, int RowR), PdPlanValues> valuesByRow,
            List<MasBudgetCategoryModel> categories,
            List<MasBudgetItemModel> items,
            GlGroupSummaryResponse glSummary)
        {
            var factoryCategory = categories.FirstOrDefault(c =>
                c.budget_category_name.Trim().StartsWith("5.", StringComparison.OrdinalIgnoreCase) &&
                c.budget_category_name.Contains("Factory expenses", StringComparison.OrdinalIgnoreCase));

            if (factoryCategory == null) return;

            var directLaborGroup = glSummary.Rows.FirstOrDefault(x =>
                NormalizePdPlanGlGroupName(x.GroupName) ==
                NormalizePdPlanGlGroupName("6. COGS - Direct labor (Wages +Welfare)"));

            if (directLaborGroup == null) return;

            var directLaborItem = items.FirstOrDefault(i =>
                i.budget_category_id == factoryCategory.budget_category_id &&
                string.Equals(i.budget_item_name.Trim(), "Direct labor", StringComparison.OrdinalIgnoreCase));

            if (directLaborItem == null) return;

            var rows = ParseBudgetItemRows(directLaborItem.budget_item_rows);
            for (var index = 0; index < rows.Count; index++)
            {
                if (!string.Equals(rows[index].Unit.Trim(), "Baht", StringComparison.OrdinalIgnoreCase))
                    continue;

                var rowR = rows[index].R ?? (directLaborItem.budget_item_id * 100 + index);
                if (!valuesByRow.TryGetValue((directLaborItem.budget_item_id, rowR), out var values))
                {
                    values = new PdPlanValues();
                    valuesByRow[(directLaborItem.budget_item_id, rowR)] = values;
                }

                values.M[1] = (double)directLaborGroup.Actual;
                break;
            }
        }

        private static string NormalizePdPlanGlGroupName(string value) =>
            string.Concat(value.Where(c => !char.IsWhiteSpace(c))).ToLowerInvariant();

        // The Direct labor Month Total Plan is sourced from the COGS Budget Rev summary.
        // If the source group or PDPlan row is unavailable, the saved PDPlan value is kept.
        private static void ApplyPdPlanDirectLaborBudgetRev(
            Dictionary<(int ItemId, int RowR), PdPlanValues> valuesByRow,
            List<MasBudgetCategoryModel> categories,
            List<MasBudgetItemModel> items,
            GlGroupSummaryResponse glSummary)
        {
            var factoryCategory = categories.FirstOrDefault(c =>
                c.budget_category_name.Trim().StartsWith("5.", StringComparison.OrdinalIgnoreCase) &&
                c.budget_category_name.Contains("Factory expenses", StringComparison.OrdinalIgnoreCase));

            if (factoryCategory == null) return;

            var directLaborGroup = glSummary.Rows.FirstOrDefault(x =>
                NormalizePdPlanGlGroupName(x.GroupName) ==
                NormalizePdPlanGlGroupName("6. COGS - Direct labor (Wages +Welfare)"));

            if (directLaborGroup == null) return;

            var directLaborItem = items.FirstOrDefault(i =>
                i.budget_category_id == factoryCategory.budget_category_id &&
                string.Equals(i.budget_item_name.Trim(), "Direct labor", StringComparison.OrdinalIgnoreCase));

            if (directLaborItem == null) return;

            var rows = ParseBudgetItemRows(directLaborItem.budget_item_rows);
            for (var index = 0; index < rows.Count; index++)
            {
                if (!string.Equals(rows[index].Unit.Trim(), "Baht", StringComparison.OrdinalIgnoreCase))
                    continue;

                var rowR = rows[index].R ?? (directLaborItem.budget_item_id * 100 + index);
                if (!valuesByRow.TryGetValue((directLaborItem.budget_item_id, rowR), out var values))
                {
                    values = new PdPlanValues();
                    valuesByRow[(directLaborItem.budget_item_id, rowR)] = values;
                }

                values.M[0] = (double)directLaborGroup.BudgetRev;
                break;
            }
        }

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

        private static List<PdPlanSection> BuildSectionsFromDb(
            List<MasBudgetCategoryModel> categories,
            List<MasBudgetItemModel> items,
            bool activeOnly,
            Dictionary<(int ItemId, int RowR), PdPlanValues>? valuesByRow = null,
            string normalizedDeptCode = "",
            IReadOnlyDictionary<int, HashSet<string>>? itemEditDepartments = null)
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

                        var rows = ParseBudgetItemRows(item.budget_item_rows);
                        if (rows.Count == 0) rows.Add(new BudgetItemRowConfig { Unit = "", Kind = "data" });
                        var itemCanEdit = CanEditPdPlanItem(item, category, normalizedDeptCode, itemEditDepartments);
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
            IReadOnlyDictionary<int, HashSet<string>>? itemEditDepartments = null)
        {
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
