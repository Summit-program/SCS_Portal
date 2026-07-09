using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Saves (or clears) the "Comment Actual" of one department for one budget month —
        /// the inline, autosave-on-blur column on the Monthly Overview tab. Keyed by period +
        /// dept rather than ot_month_id so a department that has no plan yet still gets a
        /// usable comment box; its TrnOTMonth row is created on first comment.
        /// </summary>
        public async Task<(bool success, string message)> SaveOtMonthRemarkAsync(
            OtMonthRemarkSaveRow row, string employeeId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(row.DeptCode))
                    return (false, "Department is required.");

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
                }
                else
                {
                    otMonth.modified_by   = modifierName;
                    otMonth.modified_date = now;
                }

                otMonth.ot_month_remark = string.IsNullOrWhiteSpace(row.Remark) ? null : row.Remark.Trim();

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
