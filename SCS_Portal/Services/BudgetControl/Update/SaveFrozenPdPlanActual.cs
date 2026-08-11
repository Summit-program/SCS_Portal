using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Helpers;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    // ── Request ───────────────────────────────────────────────────────────────
    public class SaveFrozenPdPlanActualItem
    {
        public int BudgetItemId { get; set; }
        public int R { get; set; }
        /// "m" = Month Total | "0".."3" = Week 1-4
        public string Tab { get; set; } = string.Empty;
        public decimal? Value { get; set; }
    }

    public class SaveFrozenPdPlanActualRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public List<SaveFrozenPdPlanActualItem> Items { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        /// <summary>
        /// Accounting-only Actual correction on an already-frozen PD Plan period — the PD Plan
        /// counterpart of SaveFrozenActualAsync (Expenses). Deliberately a separate entry point
        /// from SavePdPlanAsync, which rejects every write to a frozen month: closing the period
        /// is still what stops the Odoo sync and the owning departments from moving reported
        /// figures, and only Accounting can correct them afterwards.
        ///
        /// Both levels are writable and each writes its live column and its freeze snapshot
        /// together, so a corrected figure is what a later re-freeze compares against:
        ///   - Week ("0".."3") → budget_week_actual_override + budget_week_actual_freeze, then
        ///     the owning month's Actual is recomputed from its weeks (same rule
        ///     SyncBudgetMonthActualFromWeeksAsync and the Odoo sync use).
        ///   - Month ("m")     → budget_month_actual + budget_month_actual_freeze, written
        ///     directly and left alone by the week recompute.
        /// A Month edit therefore stands on its own: it is applied last, so when one request
        /// carries both levels the Month figure wins and the four weeks may no longer sum to it.
        /// That is the intended escape hatch for a month total that has to be reported at a value
        /// no week breakdown produces.
        ///
        /// Month and week rows the freeze never created (nothing had been entered for them) are
        /// created here already frozen, so a row that was empty at close time can still be
        /// corrected — the missing-row case SaveFrozenActualAsync handles for Expenses.
        /// </summary>
        public async Task<(bool success, string message)> SaveFrozenPdPlanActualAsync(
            SaveFrozenPdPlanActualRequest request, string employeeId)
        {
            try
            {
                var items = request?.Items ?? new List<SaveFrozenPdPlanActualItem>();
                if (items.Count == 0)
                    return (true, "Nothing to save.");

                var year = request!.Year;
                var month = request.Month;

                if (year <= 0 || month is < 1 or > 12)
                    return (false, "Invalid year or month.");

                if (!await IsAccountingUserAsync(employeeId))
                    return (false, "Accounting access required.");

                if (!await IsBudgetMonthFrozenAsync(year, month))
                    return (false, "Manual Actual adjustment is available after Monthly Freeze.");

                if (items.Any(i => i.BudgetItemId <= 0 || i.R <= 0))
                    return (false, "One or more PD Plan rows have an invalid identity.");

                if (items.Any(i => i.Tab is not ("m" or "0" or "1" or "2" or "3")))
                    return (false, "Actual corrections must target Month Total or Week 1-4.");

                if (items.GroupBy(i => (i.BudgetItemId, i.R, i.Tab)).Any(g => g.Count() > 1))
                    return (false, "The request contains duplicate Actual corrections.");

                var dbCategories = await _s1context.MasBudgetCategory
                    .OrderBy(c => c.budget_category_displayorder)
                    .ThenBy(c => c.budget_category_id)
                    .ToListAsync();

                var dbItems = await _s1context.MasBudgetItem
                    .OrderBy(i => i.budget_category_id)
                    .ThenBy(i => i.budget_item_displayorder)
                    .ToListAsync();

                var rowConfigsByItemId = await GetPdPlanRowConfigsAsync(dbItems);

                var rowsByKey = BuildSectionsFromDb(dbCategories, dbItems, rowConfigsByItemId, activeOnly: true)
                    .SelectMany(s => s.Rows)
                    .Where(r => r.ParentItemId != null)
                    .GroupBy(r => (ItemId: r.ParentItemId!.Value, RowR: r.R))
                    .ToDictionary(g => g.Key, g => g.First());

                await using var transaction = await _s1context.Database.BeginTransactionAsync();

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                // A row the period was frozen without (nothing was ever entered for it) still has
                // to be correctable, so it gets created here already frozen, carrying the period's
                // own freeze audit rather than claiming this correction closed it —
                // SaveFrozenActualAsync fills a missing Expenses row the same way.
                var freezeAudit = await _s1context.TrnBudgetMonth
                    .AsNoTracking()
                    .Where(m => m.budget_year == year
                             && m.budget_month_no == month
                             && m.budget_month_isactive
                             && m.budget_month_isfrozen)
                    .OrderByDescending(m => m.frozen_date)
                    .Select(m => new { m.frozen_by, m.frozen_date })
                    .FirstOrDefaultAsync();

                // Month rows touched by a week edit get their total recomputed; month rows named
                // by an "m" edit get that exact value instead, applied after the recompute.
                var monthRowsById = new Dictionary<int, TrnBudgetMonthModel>();
                var weekEditedMonthIds = new HashSet<int>();
                var monthOverrides = new Dictionary<int, decimal?>();

                foreach (var item in items)
                {
                    if (!rowsByKey.TryGetValue((item.BudgetItemId, item.R), out var row) || row.ParentItemId == null)
                        return (false, "One or more PD Plan rows do not match the current layout.");
                    if (row.Kind is "spacer" or "sub") continue;
                    if (IsPctUnit(row.Unit) || IsPriceUnit(row.Unit)) continue;

                    var monthRow = await _s1context.TrnBudgetMonth
                        .FirstOrDefaultAsync(m => m.budget_item_id == row.ParentItemId.Value
                                               && m.budget_item_row_r == row.R
                                               && m.budget_year == year
                                               && m.budget_month_no == month
                                               && m.budget_month_isactive);

                    if (monthRow == null)
                    {
                        monthRow = new TrnBudgetMonthModel
                        {
                            budget_year = year,
                            budget_month_no = month,
                            budget_item_id = row.ParentItemId.Value,
                            budget_item_row_r = row.R,
                            budget_month_isactive = true,
                            budget_month_isfrozen = true,
                            frozen_by = freezeAudit?.frozen_by,
                            frozen_date = freezeAudit?.frozen_date,
                            created_by = modifierName,
                            created_date = now
                        };
                        _s1context.TrnBudgetMonth.Add(monthRow);
                        await _s1context.SaveChangesAsync();
                    }
                    else if (!monthRow.budget_month_isfrozen)
                    {
                        return (false, "One or more PD Plan rows are not frozen.");
                    }

                    monthRowsById[monthRow.budget_month_id] = monthRow;

                    if (item.Tab == "m")
                    {
                        monthOverrides[monthRow.budget_month_id] = item.Value;
                        continue;
                    }

                    var weekNo = int.Parse(item.Tab) + 1;
                    var weekRow = await _s1context.TrnBudgetWeek
                        .FirstOrDefaultAsync(w => w.budget_month_id == monthRow.budget_month_id
                                               && w.budget_week_no == weekNo
                                               && w.budget_week_isactive);

                    if (weekRow == null)
                    {
                        // No week dates: they belong to the period's week configuration (Set
                        // Weeks), which is itself locked while the month is frozen — a correction
                        // must not invent them.
                        weekRow = new TrnBudgetWeekModel
                        {
                            budget_month_id = monthRow.budget_month_id,
                            budget_week_no = weekNo,
                            budget_week_isactive = true,
                            budget_week_isfrozen = true,
                            frozen_by = freezeAudit?.frozen_by,
                            frozen_date = freezeAudit?.frozen_date,
                            created_by = modifierName,
                            created_date = now
                        };
                        _s1context.TrnBudgetWeek.Add(weekRow);
                        await _s1context.SaveChangesAsync();
                    }
                    else if (!weekRow.budget_week_isfrozen)
                    {
                        return (false, $"Week {weekNo} is not frozen.");
                    }

                    weekRow.budget_week_actual_override = item.Value;
                    weekRow.budget_week_actual_freeze = item.Value;
                    weekRow.modified_by = modifierName;
                    weekRow.modified_date = now;
                    weekEditedMonthIds.Add(monthRow.budget_month_id);
                }

                await _s1context.SaveChangesAsync();
                await SyncFrozenBudgetMonthActualFromWeeksAsync(weekEditedMonthIds.ToList(), modifierName, now);

                foreach (var (monthId, value) in monthOverrides)
                {
                    var monthRow = monthRowsById[monthId];
                    monthRow.budget_month_actual = value;
                    monthRow.budget_month_actual_freeze = value;
                    monthRow.modified_by = modifierName;
                    monthRow.modified_date = now;
                }

                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, "Frozen Actual updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        /// <summary>
        /// SyncBudgetMonthActualFromWeeksAsync with the freeze snapshot kept in step — a frozen
        /// month's snapshot has to follow the corrected total, or a re-freeze would compare
        /// against the figure that was superseded.
        /// </summary>
        private async Task SyncFrozenBudgetMonthActualFromWeeksAsync(
            List<int> monthIds, string modifierName, DateTime now)
        {
            if (monthIds.Count == 0) return;

            var months = await _s1context.TrnBudgetMonth
                .Where(m => monthIds.Contains(m.budget_month_id) && m.budget_month_isactive)
                .ToListAsync();
            var weeks = await _s1context.TrnBudgetWeek
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            foreach (var month in months)
            {
                var total = weeks
                    .Where(w => w.budget_month_id == month.budget_month_id)
                    .Sum(w => w.budget_week_actual_override ?? w.budget_week_actual ?? 0m);

                month.budget_month_actual = total;
                month.budget_month_actual_freeze = total;
                month.modified_by = modifierName;
                month.modified_date = now;
            }

            await _s1context.SaveChangesAsync();
        }
    }
}
