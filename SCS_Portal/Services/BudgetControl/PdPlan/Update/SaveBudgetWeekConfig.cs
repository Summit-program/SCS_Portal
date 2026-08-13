using SCS_Portal.Services.BudgetControl.Shared;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public partial class PdPlanService
    {
        /// <summary>
        /// Accounting sets the date range of each week in a Sale &amp; PD Plan budget month. Week
        /// dates live on TrnBudgetWeek (there is no separate config table), so this auto-creates a
        /// placeholder month + four week rows for every active MasBudgetItem — even before any of
        /// them has a plan — then stamps the submitted dates onto every matching week row so all
        /// items always share one date range per week. A week may be left blank (both dates null)
        /// — it is simply cleared. Mirrors SaveOtWeekConfigAsync, keyed by item instead of dept.
        /// </summary>
        public async Task<(bool success, string message)> SaveBudgetWeekConfigAsync(
            BudgetWeekConfigSaveRequest request, string employeeId)
        {
            try
            {
                var rows = request?.Weeks;
                if (rows == null || rows.Count == 0)
                    return (false, "No week configuration to save.");

                var year  = request!.Year;
                var month = request.Month;

                var (valid, error) = BudgetWeekConfigHelper.Validate(
                    rows.Select(r => (r.WeekNo, r.StartDate, r.EndDate)), year, month);
                if (!valid) return (false, error);

                if (await IsBudgetMonthFrozenAsync(year, month))
                    return (false, "This month is frozen — unfreeze it before changing the week dates.");

                var itemIds = await _s1context.MasBudgetItem
                    .Where(i => i.budget_item_isactive)
                    .Select(i => i.budget_item_id)
                    .ToListAsync();

                if (itemIds.Count == 0)
                    return (false, "No active budget items to apply the week dates to.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                var months = await _s1context.TrnBudgetMonth
                    .Where(m => m.budget_year     == year
                             && m.budget_month_no == month
                             && m.budget_month_isactive)
                    .ToListAsync();

                // Auto-create a month row for any active item that doesn't have one yet.
                foreach (var itemId in itemIds)
                {
                    if (months.Any(m => m.budget_item_id == itemId)) continue;

                    var m = new TrnBudgetMonthModel
                    {
                        budget_year           = year,
                        budget_month_no       = month,
                        budget_item_id        = itemId,
                        budget_month_isactive = true,
                        budget_month_isfrozen = false,
                        created_by            = modifierName,
                        created_date          = now
                    };
                    _s1context.TrnBudgetMonth.Add(m);
                    months.Add(m);
                }

                await _s1context.SaveChangesAsync(); // assign ids to any new months

                var monthIds = months.Select(m => m.budget_month_id).ToList();
                var weeks = await _s1context.TrnBudgetWeek
                    .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                    .ToListAsync();

                // Ensure every month has all four week rows (create the missing ones).
                foreach (var m in months)
                {
                    for (int no = 1; no <= 4; no++)
                    {
                        if (weeks.Any(w => w.budget_month_id == m.budget_month_id && w.budget_week_no == no))
                            continue;

                        var w = new TrnBudgetWeekModel
                        {
                            budget_month_id      = m.budget_month_id,
                            budget_week_no       = no,
                            budget_week_isactive = true,
                            budget_week_isfrozen = false,
                            created_by           = modifierName,
                            created_date         = now
                        };
                        _s1context.TrnBudgetWeek.Add(w);
                        weeks.Add(w);
                    }
                }

                // Stamp the submitted dates onto every item's matching week rows.
                foreach (var r in rows)
                {
                    var start = BudgetWeekConfigHelper.AsUnspecified(r.StartDate);
                    var end   = BudgetWeekConfigHelper.AsUnspecified(r.EndDate);
                    foreach (var w in weeks.Where(w => w.budget_week_no == r.WeekNo))
                    {
                        w.budget_week_start_date = start;
                        w.budget_week_end_date   = end;
                        w.modified_by            = modifierName;
                        w.modified_date          = now;
                    }
                }

                await _s1context.SaveChangesAsync();
                return (true, "Week dates saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private async Task<bool> IsBudgetMonthFrozenAsync(int year, int month)
        {
            return await _s1context.TrnBudgetMonth
                .AnyAsync(m => m.budget_year     == year
                            && m.budget_month_no == month
                            && m.budget_month_isactive
                            && m.budget_month_isfrozen);
        }
    }
}
