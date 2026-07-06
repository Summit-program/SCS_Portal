using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Upsert OT Plan weeks for a given dept/year/month.
        /// If TrnOTMonth doesn't exist yet, it is created first.
        /// </summary>
        public async Task<(bool success, string message)> SaveOtPlanAsync(
            int year, int month, string deptCode,
            List<OtPlanSaveRow> rows, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                // 1. Ensure TrnOTMonth exists ─────────────────────────────────
                var otMonth = await _s1context.TrnOTMonth
                    .FirstOrDefaultAsync(m => m.ot_month_budget_year  == year
                                           && m.ot_month_budget_month == month
                                           && m.dept_cmb2code         == deptCode
                                           && m.ot_month_isactive     == true);

                if (otMonth == null)
                {
                    otMonth = new TrnOTMonthModel
                    {
                        ot_month_budget_year  = year,
                        ot_month_budget_month = month,
                        dept_cmb2code         = deptCode,
                        ot_month_isactive     = true,
                        created_by            = modifierName,
                        created_date          = DateTimeHelper.NowUnspecified
                    };
                    _s1context.TrnOTMonth.Add(otMonth);
                    await _s1context.SaveChangesAsync();
                }

                // 2. Aggregate monthly plan totals from rows ──────────────────
                otMonth.ot_month_plan_man     = rows.Sum(r => r.PlanMan);
                otMonth.ot_month_plan_manplan = rows.Sum(r => r.PlanOtMan);
                otMonth.ot_month_plan_hours   = rows.Sum(r => r.PlanHours);
                otMonth.ot_month_plan_amount  = rows.Sum(r => r.PlanAmount);
                otMonth.modified_by           = modifierName;
                otMonth.modified_date         = DateTimeHelper.NowUnspecified;

                // 3. Upsert each week ─────────────────────────────────────────
                foreach (var r in rows)
                {
                    var week = await _s1context.TrnOTWeek
                        .FirstOrDefaultAsync(w => w.ot_month_id   == otMonth.ot_month_id
                                               && w.ot_week_no    == r.WeekNo
                                               && w.ot_week_isactive == true);

                    if (week == null)
                    {
                        week = new TrnOTWeekModel
                        {
                            ot_month_id       = otMonth.ot_month_id,
                            ot_week_no        = r.WeekNo,
                            ot_week_isactive  = true,
                            created_by        = modifierName,
                            created_date      = DateTimeHelper.NowUnspecified
                        };
                        _s1context.TrnOTWeek.Add(week);
                    }

                    week.ot_week_start_date   = r.StartDate.HasValue
                        ? DateTime.SpecifyKind(r.StartDate.Value, DateTimeKind.Unspecified)
                        : null;
                    week.ot_week_end_date     = r.EndDate.HasValue
                        ? DateTime.SpecifyKind(r.EndDate.Value, DateTimeKind.Unspecified)
                        : null;
                    week.ot_week_plan_man     = r.PlanMan;
                    week.ot_week_plan_manplan = r.PlanOtMan;
                    week.ot_week_plan_hours   = r.PlanHours;
                    week.ot_week_plan_amount  = r.PlanAmount;
                    week.modified_by          = modifierName;
                    week.modified_date        = DateTimeHelper.NowUnspecified;
                }

                await _s1context.SaveChangesAsync();
                return (true, "OT Plan saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
