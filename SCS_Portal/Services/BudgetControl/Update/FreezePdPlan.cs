using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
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
