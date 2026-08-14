using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    /// Monthly Overview comments — keyed by dept/period rather than OtMonthId so a
    /// department with no plan yet still gets a comment box (the month row is auto-created).
    /// The tab has two comment columns; <see cref="Field"/> picks which one this row writes.
    public class OtMonthRemarkSaveRow
    {
        public int     Year     { get; set; }
        public int     Month    { get; set; }
        public string  DeptCode { get; set; } = string.Empty;
        public string? Remark   { get; set; }

        /// "compare" → ot_month_remark_compare ("Comment <MON> vs <PREV> revised").
        /// Anything else (including absent) → ot_month_remark ("Comment Actual <MON>"),
        /// so an older caller that sends no Field keeps its original behaviour.
        public string? Field    { get; set; }
    }

    public partial class OtService
    {
        /// TrnOTMonth.ot_month_remark is nvarchar(255) — anything longer is cut rather than
        /// allowed to blow up on SaveChanges. The input's maxlength matches this, and the Excel
        /// import trims to it too.
        public const int OtMonthRemarkMaxLength = 255;

        /// Normalises a comment for storage: blank becomes null, anything over the column's
        /// 255 characters is cut instead of blowing up on SaveChanges.
        public static string? TrimOtRemark(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;

            var trimmed = text.Trim();
            return trimmed.Length > OtMonthRemarkMaxLength
                ? trimmed[..OtMonthRemarkMaxLength]
                : trimmed;
        }

        /// <summary>
        /// Saves (or clears) one of the two Monthly Overview comments of a department for one
        /// budget month — the inline, autosave-on-blur columns "Comment Actual &lt;MON&gt;" and
        /// "Comment &lt;MON&gt; vs &lt;PREV&gt; revised", picked by <see cref="OtMonthRemarkSaveRow.Field"/>.
        /// Keyed by period + dept rather than ot_month_id so a department that has no plan yet
        /// still gets a usable comment box; its TrnOTMonth row is created on first comment.
        ///
        /// Allowed on a frozen month by design: freezing locks the figures, but HR and
        /// Accounting still need to explain them afterwards.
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

                if (string.Equals(row.Field, "compare", StringComparison.OrdinalIgnoreCase))
                    otMonth.ot_month_remark_compare = TrimOtRemark(row.Remark);
                else
                    otMonth.ot_month_remark = TrimOtRemark(row.Remark);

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
