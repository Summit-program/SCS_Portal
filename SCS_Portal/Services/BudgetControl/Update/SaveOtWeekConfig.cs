using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Accounting sets the date range of each week in a budget month. Week dates live on
        /// TrnOTWeek (there is no separate config table), so this auto-creates a placeholder
        /// month + four week rows for every department in the dashboard's dept list — even
        /// before any of them has a plan — then stamps the submitted dates onto every
        /// matching week row so all departments always share one date range per week.
        /// A week may be left blank (both dates null) — it is simply cleared.
        /// </summary>
        public async Task<(bool success, string message)> SaveOtWeekConfigAsync(
            OtWeekConfigSaveRequest request, string employeeId)
        {
            try
            {
                var rows = request?.Weeks;
                if (rows == null || rows.Count == 0)
                    return (false, "No week configuration to save.");

                var year  = request.Year;
                var month = request.Month;

                if (rows.Any(r => r.Year != year || r.Month != month))
                    return (false, "All weeks must belong to the same budget month.");

                var (valid, error) = ValidateWeekConfig(
                    rows.Select(r => (r.WeekNo, r.StartDate, r.EndDate)), year, month);
                if (!valid) return (false, error);

                if (await IsOtMonthFrozenAsync(year, month))
                    return (false, "This month is frozen — unfreeze it before changing the week dates.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                // Dept universe — the dashboard's fixed dept list, sent by the client.
                var deptCodes = (request.DeptCodes ?? new List<string>())
                    .Select(d => d?.Trim() ?? string.Empty)
                    .Where(d => d.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var months = await _s1context.TrnOTMonth
                    .Where(m => m.ot_month_budget_year  == year
                             && m.ot_month_budget_month == month
                             && m.ot_month_isactive     == true)
                    .ToListAsync();

                // Auto-create a month row for any dept in the universe that doesn't have one.
                foreach (var dept in deptCodes)
                {
                    if (months.Any(m => string.Equals(m.dept_cmb2code, dept, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    var m = new TrnOTMonthModel
                    {
                        ot_month_budget_year  = year,
                        ot_month_budget_month = month,
                        dept_cmb2code         = dept,
                        ot_month_isactive     = true,
                        created_by            = modifierName,
                        created_date          = now
                    };
                    _s1context.TrnOTMonth.Add(m);
                    months.Add(m);
                }

                if (months.Count == 0)
                    return (false, "No departments to apply the week dates to.");

                await _s1context.SaveChangesAsync(); // assign ids to any new months

                var monthIds = months.Select(m => m.ot_month_id).ToList();
                var weeks = await _s1context.TrnOTWeek
                    .Where(w => monthIds.Contains(w.ot_month_id) && w.ot_week_isactive == true)
                    .ToListAsync();

                // Ensure every month has all four week rows (create the missing ones).
                foreach (var m in months)
                {
                    for (int no = 1; no <= 4; no++)
                    {
                        if (weeks.Any(w => w.ot_month_id == m.ot_month_id && w.ot_week_no == no))
                            continue;

                        var w = new TrnOTWeekModel
                        {
                            ot_month_id      = m.ot_month_id,
                            ot_week_no       = no,
                            ot_week_isactive = true,
                            created_by       = modifierName,
                            created_date     = now
                        };
                        _s1context.TrnOTWeek.Add(w);
                        weeks.Add(w);
                    }
                }

                // Stamp the submitted dates onto every dept's matching week rows.
                foreach (var r in rows)
                {
                    var start = AsUnspecified(r.StartDate);
                    var end   = AsUnspecified(r.EndDate);
                    foreach (var w in weeks.Where(w => w.ot_week_no == r.WeekNo))
                    {
                        w.ot_week_start_date = start;
                        w.ot_week_end_date   = end;
                        w.modified_by        = modifierName;
                        w.modified_date      = now;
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

        // ── Validation: each range is sane, sits inside the month, and no two overlap ──
        // Shared by OT ("Set Weeks" on OTDashboard) and Sale & PD Plan (SaveBudgetWeekConfig) —
        // both stamp four week ranges onto a budget month, so they enforce the same rules.
        private static (bool valid, string error) ValidateWeekConfig(
            IEnumerable<(int WeekNo, DateTime? StartDate, DateTime? EndDate)> weeks, int year, int month)
        {
            if (year < 2000 || month < 1 || month > 12)
                return (false, "Invalid budget period.");

            var rows       = weeks.ToList();
            var monthStart = new DateTime(year, month, 1);
            var monthEnd   = monthStart.AddMonths(1).AddDays(-1);

            foreach (var r in rows)
            {
                if (r.WeekNo < 1 || r.WeekNo > 4)
                    return (false, $"Invalid week number: {r.WeekNo}.");

                // Both blank = week intentionally cleared. One blank = half-entered range.
                if (r.StartDate == null && r.EndDate == null) continue;
                if (r.StartDate == null || r.EndDate == null)
                    return (false, $"Week {r.WeekNo}: both a start and an end date are required.");

                if (r.EndDate.Value.Date < r.StartDate.Value.Date)
                    return (false, $"Week {r.WeekNo}: the end date must not be before the start date.");

                if (r.StartDate.Value.Date < monthStart || r.EndDate.Value.Date > monthEnd)
                {
                    // Fixed culture — a Thai request culture would otherwise print the Buddhist year.
                    var period = monthStart.ToString("MMM yyyy", new System.Globalization.CultureInfo("en-US"));
                    return (false, $"Week {r.WeekNo}: the dates must fall inside {period}.");
                }
            }

            var ranges = rows
                .Where(r => r.StartDate != null && r.EndDate != null)
                .OrderBy(r => r.StartDate!.Value)
                .ToList();

            for (int i = 1; i < ranges.Count; i++)
            {
                if (ranges[i].StartDate!.Value.Date <= ranges[i - 1].EndDate!.Value.Date)
                    return (false, $"Week {ranges[i - 1].WeekNo} and week {ranges[i].WeekNo} overlap.");
            }

            return (true, string.Empty);
        }

        private async Task<bool> IsOtMonthFrozenAsync(int year, int month)
        {
            return await _s1context.TrnOTMonth
                .AnyAsync(m => m.ot_month_budget_year == year
                            && m.ot_month_budget_month == month
                            && m.ot_month_isactive == true
                            && m.ot_month_isfrozen == true);
        }

        private static DateTime? AsUnspecified(DateTime? value) =>
            value.HasValue ? DateTime.SpecifyKind(value.Value.Date, DateTimeKind.Unspecified) : null;
    }
}
