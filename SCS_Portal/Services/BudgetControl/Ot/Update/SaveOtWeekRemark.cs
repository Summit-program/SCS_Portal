using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    /// Weekly Wk1-4 tab "Comment" — keyed by dept/period/week rather than OtWeekId so a
    /// department with no plan yet still gets a comment box (the month/week rows are
    /// auto-created, same as OtWeekPlanSaveRow).
    public class OtWeekRemarkSaveRow
    {
        public int     Year     { get; set; }
        public int     Month    { get; set; }
        public string  DeptCode { get; set; } = string.Empty;
        public int     WeekNo   { get; set; }
        public string? Remark   { get; set; }
    }

    public partial class OtService
    {
        /// <summary>
        /// Saves (or clears) the "Comment" of one department for one budget week — the
        /// inline, autosave-on-blur column on the Weekly Wk1-4 tab. Keyed by period + dept +
        /// week rather than OtWeekId so a department that has no plan yet still gets a usable
        /// comment box; its TrnOTMonth/TrnOTWeek rows are auto-created on first comment
        /// (mirrors SaveOtWeekPlanAsync).
        /// </summary>
        public async Task<(bool success, string message)> SaveOtWeekRemarkAsync(
            OtWeekRemarkSaveRow row, string employeeId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(row.DeptCode))
                    return (false, "Department is required.");

                if (row.WeekNo < 1 || row.WeekNo > 4)
                    return (false, "Invalid week.");

                var otMonth = await _s1context.TrnOTMonth
                    .FirstOrDefaultAsync(m => m.ot_month_budget_year  == row.Year
                                           && m.ot_month_budget_month == row.Month
                                           && m.dept_cmb2code         == row.DeptCode
                                           && m.ot_month_isactive     == true);

                if (otMonth?.ot_month_isfrozen == true)
                    return (false, "This month is frozen — the comment cannot be changed.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                if (otMonth == null)
                {
                    otMonth = new TrnOTMonthModel
                    {
                        ot_month_budget_year  = row.Year,
                        ot_month_budget_month = row.Month,
                        dept_cmb2code         = row.DeptCode,
                        ot_month_isactive     = true,
                        created_by            = modifierName,
                        created_date          = now
                    };
                    _s1context.TrnOTMonth.Add(otMonth);
                    await _s1context.SaveChangesAsync();
                }

                var week = await _s1context.TrnOTWeek
                    .FirstOrDefaultAsync(w => w.ot_month_id      == otMonth.ot_month_id
                                           && w.ot_week_no       == row.WeekNo
                                           && w.ot_week_isactive == true);

                if (week == null)
                {
                    week = new TrnOTWeekModel
                    {
                        ot_month_id      = otMonth.ot_month_id,
                        ot_week_no       = row.WeekNo,
                        ot_week_isactive = true,
                        created_by       = modifierName,
                        created_date     = now
                    };
                    _s1context.TrnOTWeek.Add(week);
                }
                else
                {
                    week.modified_by   = modifierName;
                    week.modified_date = now;
                }

                // ot_week_remark is nvarchar(255), same as the monthly one — cut rather than throw.
                week.ot_week_remark = TrimOtRemark(row.Remark);

                await _s1context.SaveChangesAsync();
                return (true, "Comment saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
