using SCS_Portal.Services.BudgetControl.Shared;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    // ── Week config DTOs (Sale & PD Plan) ─────────────────────────────────────
    public class BudgetWeekConfigDto
    {
        public int       WeekNo    { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate   { get; set; }
        public string    Label     { get; set; } = string.Empty;   // e.g. "1–7 Jul"

        /// Inclusive day count of the range — 0 when the week hasn't been configured yet.
        public int       Days      { get; set; }
    }

    public class BudgetWeekConfigSaveRow
    {
        public int       WeekNo    { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate   { get; set; }
    }

    /// Accounting "Set Weeks" payload for Sale & PD Plan. Unlike OT (which needs the client's
    /// dept list), the item universe is the active MasBudgetItem set, so the server resolves it
    /// itself — the client only sends the period and the four ranges.
    public class BudgetWeekConfigSaveRequest
    {
        public int                          Year  { get; set; }
        public int                          Month { get; set; }
        public List<BudgetWeekConfigSaveRow> Weeks { get; set; } = new();
    }

    public partial class PdPlanService
    {
        /// <summary>
        /// The Accounting-defined date range of each week in a Sale &amp; PD Plan budget month.
        /// Always returns exactly four rows (Wk1–Wk4); weeks that haven't been configured yet
        /// come back with null dates and Days = 0, so the UI renders the strip without branching.
        /// Dates live on TrnBudgetWeek (stamped identically across every budget item), so we take
        /// the first non-null range found for each week number.
        /// </summary>
        public async Task<List<BudgetWeekConfigDto>> GetBudgetWeekConfigsAsync(int year, int month)
        {
            var weeks = await (from w in _s1context.TrnBudgetWeek.AsNoTracking()
                               join m in _s1context.TrnBudgetMonth.AsNoTracking()
                                    on w.budget_month_id equals m.budget_month_id
                               where m.budget_year           == year
                                  && m.budget_month_no       == month
                                  && m.budget_month_isactive
                                  && w.budget_week_isactive
                               select new { w.budget_week_no, w.budget_week_start_date, w.budget_week_end_date })
                              .ToListAsync();

            return Enumerable.Range(1, 4).Select(no =>
            {
                var cfg = weeks.FirstOrDefault(w => w.budget_week_no == no
                                                 && w.budget_week_start_date != null
                                                 && w.budget_week_end_date   != null);
                return new BudgetWeekConfigDto
                {
                    WeekNo    = no,
                    StartDate = cfg?.budget_week_start_date,
                    EndDate   = cfg?.budget_week_end_date,
                    Label     = BudgetWeekConfigHelper.BuildWeekLabel(cfg?.budget_week_start_date, cfg?.budget_week_end_date),
                    Days      = BudgetWeekConfigHelper.CountDays(cfg?.budget_week_start_date, cfg?.budget_week_end_date)
                };
            }).ToList();
        }
    }
}
