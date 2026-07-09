using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// The Accounting-defined date range of each week in a budget month. Always returns
        /// exactly four rows (Wk1–Wk4); weeks that haven't been configured yet come back with
        /// null dates and Days = 0, so the UI can render the whole strip without branching.
        /// Week dates live on TrnOTWeek (stamped identically across every dept), so we pull
        /// the first non-null range found for each week number.
        /// </summary>
        public async Task<List<OtWeekConfigDto>> GetOtWeekConfigsAsync(int year, int month)
        {
            var weeks = await (from w in _s1context.TrnOTWeek.AsNoTracking()
                               join m in _s1context.TrnOTMonth.AsNoTracking()
                                    on w.ot_month_id equals m.ot_month_id
                               where m.ot_month_budget_year  == year
                                  && m.ot_month_budget_month == month
                                  && m.ot_month_isactive     == true
                                  && w.ot_week_isactive      == true
                               select new { w.ot_week_no, w.ot_week_start_date, w.ot_week_end_date })
                              .ToListAsync();

            return Enumerable.Range(1, 4).Select(no =>
            {
                var cfg = weeks.FirstOrDefault(w => w.ot_week_no == no
                                                 && w.ot_week_start_date != null
                                                 && w.ot_week_end_date   != null);
                return new OtWeekConfigDto
                {
                    WeekNo    = no,
                    StartDate = cfg?.ot_week_start_date,
                    EndDate   = cfg?.ot_week_end_date,
                    Label     = BuildWeekLabel(cfg?.ot_week_start_date, cfg?.ot_week_end_date),
                    Days      = CountDays(cfg?.ot_week_start_date, cfg?.ot_week_end_date)
                };
            }).ToList();
        }

        // ── Helpers (shared by GetOtTable / SaveOtWeekConfig) ──────────────────────
        private static string BuildWeekLabel(DateTime? start, DateTime? end)
        {
            if (start == null || end == null) return string.Empty;
            var fmt = new System.Globalization.CultureInfo("en-US");
            var startMonth = fmt.DateTimeFormat.GetAbbreviatedMonthName(start.Value.Month);
            var endMonth   = fmt.DateTimeFormat.GetAbbreviatedMonthName(end.Value.Month);

            // A week that straddles a month boundary needs both month names to stay unambiguous.
            return start.Value.Month == end.Value.Month
                ? $"{start.Value.Day}–{end.Value.Day} {startMonth}"
                : $"{start.Value.Day} {startMonth} – {end.Value.Day} {endMonth}";
        }

        private static int CountDays(DateTime? start, DateTime? end)
        {
            if (start == null || end == null || end < start) return 0;
            return (end.Value.Date - start.Value.Date).Days + 1;
        }
    }
}
