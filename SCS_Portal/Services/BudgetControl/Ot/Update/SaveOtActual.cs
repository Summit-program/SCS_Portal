using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    public class OtActualSaveRow
    {
        public int     OtWeekId      { get; set; }
        public int     ActualMan     { get; set; }
        public decimal ActualHours   { get; set; }
        public decimal ActualAmount  { get; set; }
    }

    public class OtMonthActualSaveRow
    {
        public int     OtMonthId     { get; set; }
        public int     ActualMan     { get; set; }
        public decimal ActualHours   { get; set; }
        public decimal ActualAmount  { get; set; }
    }

    public partial class OtService
    {
        // ── Save Week Actual ──────────────────────────────────────────────────
        public async Task<(bool success, string message)> SaveOtWeekActualAsync(
            List<OtActualSaveRow> rows, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var weekIds = rows.Select(r => r.OtWeekId).ToList();
                var weeks   = await _s1context.TrnOTWeek
                    .Where(w => weekIds.Contains(w.ot_week_id))
                    .ToListAsync();

                foreach (var row in rows)
                {
                    var week = weeks.FirstOrDefault(w => w.ot_week_id == row.OtWeekId);
                    if (week == null) continue;

                    week.ot_week_actual_man    = row.ActualMan;
                    week.ot_week_actual_hours  = row.ActualHours;
                    week.ot_week_actual_amount = row.ActualAmount;
                    week.modified_by           = modifierName;
                    week.modified_date         = DateTimeHelper.NowUnspecified;
                }

                await _s1context.SaveChangesAsync();

                // Sync month actual totals from weeks ─────────────────────────
                var monthIds = weeks.Select(w => w.ot_month_id).Distinct().ToList();
                await SyncMonthActualFromWeeksAsync(monthIds, modifierName);

                return (true, "Actual saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // ── Save Month Actual (Monthly tab) ───────────────────────────────────
        public async Task<(bool success, string message)> SaveOtMonthActualAsync(
            OtMonthActualSaveRow row, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var m = await _s1context.TrnOTMonth
                    .FirstOrDefaultAsync(x => x.ot_month_id == row.OtMonthId);
                if (m == null)
                    return (false, "Record not found.");

                m.ot_month_actual_man    = row.ActualMan;
                m.ot_month_actual_hours  = row.ActualHours;
                m.ot_month_actual_amount = row.ActualAmount;
                m.modified_by            = modifierName;
                m.modified_date          = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                return (true, "Monthly actual saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // ── Sync helper: roll up week actuals → month ─────────────────────────
        private async Task SyncMonthActualFromWeeksAsync(List<int> monthIds, string modifierName)
        {
            var months = await _s1context.TrnOTMonth
                .Where(m => monthIds.Contains(m.ot_month_id))
                .ToListAsync();

            var allWeeks = await _s1context.TrnOTWeek
                .Where(w => monthIds.Contains(w.ot_month_id) && w.ot_week_isactive == true)
                .ToListAsync();

            foreach (var m in months)
            {
                var wks = allWeeks.Where(w => w.ot_month_id == m.ot_month_id).ToList();
                // Same split as the Plan roll-up: the sheet's monthly Actual Man (Jul's JS) is
                // typed in, only Hrs/Baht are week formulas (JT = =IA+IK+IU+JE).
                m.ot_month_actual_man    = SeedMonthHeadcount(m.ot_month_actual_man, wks, w => w.ot_week_actual_man);
                m.ot_month_actual_hours  = wks.Sum(w => w.ot_week_actual_hours  ?? 0);
                m.ot_month_actual_amount = wks.Sum(w => w.ot_week_actual_amount ?? 0);
                m.modified_by            = modifierName;
                m.modified_date          = DateTimeHelper.NowUnspecified;
            }

            await _s1context.SaveChangesAsync();
        }
    }
}
