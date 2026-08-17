using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    public class OtFreezeRequest
    {
        public int Year  { get; set; }
        public int Month { get; set; }

        /// dept_cmb2code — empty = all depts for that period.
        public string? DeptCode { get; set; }
    }

    public partial class OtService
    {
        public async Task<(bool success, string message)> FreezeOtAsync(
            OtFreezeRequest request, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var query = _s1context.TrnOTMonth
                    .Where(m => m.ot_month_budget_year  == request.Year
                             && m.ot_month_budget_month == request.Month
                             && m.ot_month_isactive     == true
                             && m.ot_month_isfrozen     != true);

                if (!string.IsNullOrEmpty(request.DeptCode))
                    query = query.Where(m => m.dept_cmb2code == request.DeptCode);

                var records = await query.ToListAsync();

                if (!records.Any())
                    return (false, "No active records found to freeze.");

                var now = DateTimeHelper.NowUnspecified;
                foreach (var m in records)
                {
                    m.ot_month_isfrozen               = true;
                    m.ot_month_frozenby               = modifierName;
                    m.ot_month_frozendate             = now;
                    // Snapshot actual values at freeze time
                    m.ot_month_actual_freeze_hours    = m.ot_month_actual_hours;
                    m.ot_month_actual_freeze_amount   = m.ot_month_actual_amount;
                    m.modified_by                     = modifierName;
                    m.modified_date                   = now;
                }

                await _s1context.SaveChangesAsync();
                return (true, "OT frozen successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<(bool success, string message)> UnFreezeOtAsync(
            OtFreezeRequest request, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var query = _s1context.TrnOTMonth
                    .Where(m => m.ot_month_budget_year  == request.Year
                             && m.ot_month_budget_month == request.Month
                             && m.ot_month_isactive     == true
                             && m.ot_month_isfrozen     == true);

                if (!string.IsNullOrEmpty(request.DeptCode))
                    query = query.Where(m => m.dept_cmb2code == request.DeptCode);

                var records = await query.ToListAsync();

                if (!records.Any())
                    return (false, "No frozen records found.");

                var now = DateTimeHelper.NowUnspecified;
                foreach (var m in records)
                {
                    m.ot_month_isfrozen   = false;
                    m.ot_month_frozenby   = null;
                    m.ot_month_frozendate = null;
                    m.modified_by         = modifierName;
                    m.modified_date       = now;
                }

                await _s1context.SaveChangesAsync();
                return (true, "OT unfrozen successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
