using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    /// Inline weekly-tab Plan save — keyed by Year/Month/DeptCode/WeekNo (not OtWeekId,
    /// which may not exist yet) so the service can auto-create the month/week on first edit.
    /// The week's date range is NOT sent by the client — it is inherited server-side from a
    /// sibling week row of the same period (Accounting sets it via "Set Weeks").
    public class OtWeekPlanSaveRow
    {
        public int     Year          { get; set; }
        public int     Month         { get; set; }
        public string  DeptCode      { get; set; } = string.Empty;
        public int     WeekNo        { get; set; }
        public int     PlanMan       { get; set; }
        public int     PlanOtMan     { get; set; }
        public decimal PlanHours     { get; set; }
        public decimal PlanAmount    { get; set; }
    }

    public partial class OtService
    {
        /// <summary>
        /// Inline weekly-tab Plan save. Each row is one department's one week — auto-creates
        /// the TrnOTMonth/TrnOTWeek if they don't exist yet. After upserting, the month totals
        /// are always re-summed from every active week in the DB (never from the submitted
        /// rows alone), so saving a single week can never zero out the other weeks' plan.
        /// Week date ranges are Accounting-owned (via "Set Weeks"), never from the client —
        /// a newly-created week inherits its dates from a sibling week row of the same period.
        /// </summary>
        public async Task<(bool success, string message)> SaveOtWeekPlanAsync(
            List<OtWeekPlanSaveRow> rows, string employeeId)
        {
            try
            {
                if (rows == null || rows.Count == 0)
                    return (true, "Nothing to save.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;
                var monthIds = new HashSet<int>();

                // Week date ranges are shared across all depts for a period and live on
                // TrnOTWeek. Pull them from any existing sibling week row so a newly-created
                // week inherits the dates Accounting already set via "Set Weeks".
                var siblingWeekDates = await (from w in _s1context.TrnOTWeek.AsNoTracking()
                                              join m in _s1context.TrnOTMonth.AsNoTracking()
                                                   on w.ot_month_id equals m.ot_month_id
                                              where m.ot_month_budget_year  == rows[0].Year
                                                 && m.ot_month_budget_month == rows[0].Month
                                                 && m.ot_month_isactive     == true
                                                 && w.ot_week_isactive      == true
                                                 && w.ot_week_start_date    != null
                                              select new { w.ot_week_no, w.ot_week_start_date, w.ot_week_end_date })
                                             .ToListAsync();

                var weekDates = siblingWeekDates
                    .Where(x => x.ot_week_no != null)
                    .GroupBy(x => x.ot_week_no!.Value)
                    .ToDictionary(g => g.Key, g => g.First());

                foreach (var r in rows)
                {
                    var otMonth = await _s1context.TrnOTMonth
                        .FirstOrDefaultAsync(m => m.ot_month_budget_year  == r.Year
                                               && m.ot_month_budget_month == r.Month
                                               && m.dept_cmb2code         == r.DeptCode
                                               && m.ot_month_isactive     == true);

                    // Row-scoped, like the Actual path: OT freezes one department at a time, so
                    // this asks whether *this* department's month is closed, not the period.
                    // A month that does not exist yet cannot be frozen, so only the found row
                    // needs the test.
                    if (otMonth?.ot_month_isfrozen == true)
                        return (false, "This month is frozen — unfreeze it before changing the plan.");

                    if (otMonth == null)
                    {
                        otMonth = new TrnOTMonthModel
                        {
                            ot_month_budget_year  = r.Year,
                            ot_month_budget_month = r.Month,
                            dept_cmb2code         = r.DeptCode,
                            ot_month_isactive     = true,
                            created_by            = modifierName,
                            created_date          = now
                        };
                        _s1context.TrnOTMonth.Add(otMonth);
                        await _s1context.SaveChangesAsync();
                    }

                    var week = await _s1context.TrnOTWeek
                        .FirstOrDefaultAsync(w => w.ot_month_id      == otMonth.ot_month_id
                                               && w.ot_week_no       == r.WeekNo
                                               && w.ot_week_isactive == true);

                    if (week == null)
                    {
                        week = new TrnOTWeekModel
                        {
                            ot_month_id      = otMonth.ot_month_id,
                            ot_week_no       = r.WeekNo,
                            ot_week_isactive = true,
                            created_by       = modifierName,
                            created_date     = now
                        };
                        _s1context.TrnOTWeek.Add(week);
                    }

                    if (weekDates.TryGetValue(r.WeekNo, out var wd))
                    {
                        week.ot_week_start_date = wd.ot_week_start_date;
                        week.ot_week_end_date   = wd.ot_week_end_date;
                    }
                    week.ot_week_plan_man     = r.PlanMan;
                    week.ot_week_plan_manplan = r.PlanOtMan;
                    week.ot_week_plan_hours   = r.PlanHours;
                    week.ot_week_plan_amount  = r.PlanAmount;
                    week.modified_by          = modifierName;
                    week.modified_date        = now;

                    monthIds.Add(otMonth.ot_month_id);
                }

                await _s1context.SaveChangesAsync();
                await SyncMonthPlanFromWeeksAsync(monthIds.ToList(), modifierName);

                return (true, "OT Plan saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // ── Sync helper: roll up week plans → month (mirrors SyncMonthActualFromWeeksAsync) ──
        private async Task SyncMonthPlanFromWeeksAsync(List<int> monthIds, string modifierName)
        {
            var months = await _s1context.TrnOTMonth
                .Where(m => monthIds.Contains(m.ot_month_id))
                .ToListAsync();

            var allWeeks = await _s1context.TrnOTWeek
                .Where(w => monthIds.Contains(w.ot_month_id) && w.ot_week_isactive == true)
                .ToListAsync();

            var now = DateTimeHelper.NowUnspecified;
            foreach (var m in months)
            {
                var wks = allWeeks.Where(w => w.ot_month_id == m.ot_month_id).ToList();
                // Hrs/Baht roll up from the weeks; Man / Man-Plan-OT don't — the workbook keeps
                // the month's own headcount and the weeks only seed it once (SeedMonthHeadcount).
                m.ot_month_plan_man     = SeedMonthHeadcount(m.ot_month_plan_man,     wks, w => w.ot_week_plan_man);
                m.ot_month_plan_manplan = SeedMonthHeadcount(m.ot_month_plan_manplan, wks, w => w.ot_week_plan_manplan);
                m.ot_month_plan_hours   = wks.Sum(w => w.ot_week_plan_hours   ?? 0);
                m.ot_month_plan_amount  = wks.Sum(w => w.ot_week_plan_amount  ?? 0);
                m.modified_by           = modifierName;
                m.modified_date         = now;
            }

            await _s1context.SaveChangesAsync();
        }
    }
}
