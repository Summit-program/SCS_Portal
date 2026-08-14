using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    public class OtWeekConfigDto
    {
        public int       WeekNo      { get; set; }
        public DateTime? StartDate   { get; set; }
        public DateTime? EndDate     { get; set; }
        public string    Label       { get; set; } = string.Empty;   // e.g. "1–12 Jul"

        /// Inclusive day count of the range — 0 when the week hasn't been configured yet.
        public int       Days        { get; set; }
    }

    public partial class OtService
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
                    Label     = BudgetWeekConfigHelper.BuildWeekLabel(cfg?.ot_week_start_date, cfg?.ot_week_end_date),
                    Days      = BudgetWeekConfigHelper.CountDays(cfg?.ot_week_start_date, cfg?.ot_week_end_date)
                };
            }).ToList();
        }

    }
}
