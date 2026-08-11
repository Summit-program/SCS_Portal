using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class FreezeMonthRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }

    public partial class BudgetControlService
    {
        /// <summary>
        /// Closes a PD Plan period. The guards that read budget_month_isfrozen /
        /// budget_week_isfrozen already existed (SyncPdPlanActualAsync, SavePdPlanAsync,
        /// SaveBudgetWeekConfigAsync) but nothing ever set the flag, so a closed month could
        /// still be overwritten by the next Odoo sync — an MO cancelled after the close
        /// silently moved a figure that had already been reported.
        ///
        /// Freezing covers the whole month across every budget item, matching FreezeMonthAsync
        /// (Expenses). The actual snapshot columns are written the same way OT and Expenses
        /// write theirs: kept as history, not read back by the query side.
        /// </summary>
        public async Task<(bool success, string message)> FreezePdPlanAsync(
            FreezeMonthRequest request, string employeeId)
        {
            try
            {
                if (request.Year <= 0 || request.Month is < 1 or > 12)
                    return (false, "Invalid year or month.");

                var months = await _s1context.TrnBudgetMonth
                    .Where(m => m.budget_year == request.Year
                             && m.budget_month_no == request.Month
                             && m.budget_month_isactive
                             && !m.budget_month_isfrozen)
                    .ToListAsync();

                if (months.Count == 0)
                {
                    var anyActive = await _s1context.TrnBudgetMonth
                        .AnyAsync(m => m.budget_year == request.Year
                                    && m.budget_month_no == request.Month
                                    && m.budget_month_isactive);

                    return anyActive
                        ? (true, "This month is already frozen.")
                        : (false, "No active PD Plan rows found for this period.");
                }

                // Completeness gate, mirroring FreezeMonthAsync (Expenses): freezing closes the
                // month for every budget item at once, so a category nobody filled in would be
                // locked at zero permanently.
                var emptyCategories = await GetCategoriesWithZeroPdPlanAsync(request.Year, request.Month);
                if (emptyCategories.Count > 0)
                {
                    return (false,
                        "Cannot freeze: the following category(ies) have no Plan or Actual for this period: " +
                        $"{string.Join(", ", emptyCategories)}.");
                }

                var monthIds = months.Select(m => m.budget_month_id).ToList();
                var weeks = await _s1context.TrnBudgetWeek
                    .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                    .ToListAsync();

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                foreach (var w in weeks)
                {
                    w.budget_week_isfrozen = true;
                    w.frozen_by = modifierName;
                    w.frozen_date = now;
                    // Snapshot what the week is actually worth right now — the hand-keyed
                    // override wins over the synced value, same precedence the month total uses.
                    w.budget_week_actual_freeze = w.budget_week_actual_override ?? w.budget_week_actual;
                    w.modified_by = modifierName;
                    w.modified_date = now;
                }

                foreach (var m in months)
                {
                    m.budget_month_isfrozen = true;
                    m.frozen_by = modifierName;
                    m.frozen_date = now;
                    m.budget_month_actual_freeze = m.budget_month_actual;
                    m.modified_by = modifierName;
                    m.modified_date = now;
                }

                await _s1context.SaveChangesAsync();
                return (true, "PD Plan month frozen successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        /// <summary>
        /// Names of the active categories that have nothing entered for the period — the PD Plan
        /// counterpart of GetDeptsWithZeroExpenseAsync. Gated at category level rather than item
        /// level on purpose: a single item legitimately sits at zero for a month (a product with
        /// no sale), a whole category does not. A category with no active items at all is skipped
        /// — a freshly created, still-empty category must not block every freeze.
        /// </summary>
        private async Task<List<string>> GetCategoriesWithZeroPdPlanAsync(int year, int month)
        {
            var categoryByItemId = await _s1context.MasBudgetItem
                .AsNoTracking()
                .Where(i => i.budget_item_isactive)
                .ToDictionaryAsync(i => i.budget_item_id, i => i.budget_category_id);

            if (categoryByItemId.Count == 0)
                return new List<string>();

            var categoriesWithItems = categoryByItemId.Values.ToHashSet();

            var activeCategories = await _s1context.MasBudgetCategory
                .AsNoTracking()
                .Where(c => c.budget_category_isactive)
                .OrderBy(c => c.budget_category_displayorder)
                .ThenBy(c => c.budget_category_name)
                .Select(c => new { c.budget_category_id, c.budget_category_name })
                .ToListAsync();

            var monthRows = await _s1context.TrnBudgetMonth
                .AsNoTracking()
                .Where(m => m.budget_year == year
                         && m.budget_month_no == month
                         && m.budget_month_isactive)
                .Select(m => new { m.budget_item_id, m.budget_month_plan, m.budget_month_actual })
                .ToListAsync();

            var totalByCategory = monthRows
                .Where(m => categoryByItemId.ContainsKey(m.budget_item_id))
                .GroupBy(m => categoryByItemId[m.budget_item_id])
                .ToDictionary(g => g.Key,
                              g => g.Sum(m => (m.budget_month_plan ?? 0) + (m.budget_month_actual ?? 0)));

            return activeCategories
                .Where(c => categoriesWithItems.Contains(c.budget_category_id))
                .Where(c => !totalByCategory.TryGetValue(c.budget_category_id, out var total) || total == 0)
                .Select(c => c.budget_category_name)
                .ToList();
        }

        /// <summary>
        /// Reopens a frozen PD Plan period. The freeze snapshots are left in place — they are
        /// the record of what the month was worth at close time, so a later re-freeze can be
        /// compared against them (same as UnFreezeOtAsync).
        /// </summary>
        public async Task<(bool success, string message)> UnfreezePdPlanAsync(
            FreezeMonthRequest request, string employeeId)
        {
            try
            {
                if (request.Year <= 0 || request.Month is < 1 or > 12)
                    return (false, "Invalid year or month.");

                var months = await _s1context.TrnBudgetMonth
                    .Where(m => m.budget_year == request.Year
                             && m.budget_month_no == request.Month
                             && m.budget_month_isactive
                             && m.budget_month_isfrozen)
                    .ToListAsync();

                if (months.Count == 0)
                    return (false, "No frozen PD Plan rows found for this period.");

                var monthIds = months.Select(m => m.budget_month_id).ToList();
                var weeks = await _s1context.TrnBudgetWeek
                    .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                    .ToListAsync();

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                foreach (var w in weeks)
                {
                    w.budget_week_isfrozen = false;
                    w.frozen_by = null;
                    w.frozen_date = null;
                    w.modified_by = modifierName;
                    w.modified_date = now;
                }

                foreach (var m in months)
                {
                    m.budget_month_isfrozen = false;
                    m.frozen_by = null;
                    m.frozen_date = null;
                    m.modified_by = modifierName;
                    m.modified_date = now;
                }

                await _s1context.SaveChangesAsync();
                return (true, "PD Plan month unfrozen successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
