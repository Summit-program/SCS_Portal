using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Inline weekly-tab Revise save. Each row is one department's one week. Revise never
        /// auto-creates — the TrnOTMonth/TrnOTWeek must already exist (Plan first). Every call
        /// mints a brand-new current TrnOTWeekVersion + TrnOTMonthVersion (full revision
        /// history is kept — no in-place updates), with the month-level total always
        /// recomputed from the DB: the value just saved for edited weeks, plus each other
        /// week's existing current revision (or its plain Plan value if never revised).
        /// </summary>
        public async Task<(bool success, string message)> SaveOtWeekReviseAsync(
            List<OtWeekReviseSaveRow> rows, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                // 1. Resolve every row to its existing TrnOTMonth + TrnOTWeek — fail clearly
                //    if Plan hasn't been entered for that week yet (no auto-create here).
                var resolved = new List<(OtWeekReviseSaveRow row, TrnOTMonthModel month, TrnOTWeekModel week)>();
                foreach (var r in rows)
                {
                    var otMonth = await _s1context.TrnOTMonth
                        .FirstOrDefaultAsync(m => m.ot_month_budget_year  == r.Year
                                               && m.ot_month_budget_month == r.Month
                                               && m.dept_cmb2code         == r.DeptCode
                                               && m.ot_month_isactive     == true);
                    if (otMonth == null)
                        return (false, $"ยังไม่มีแผน (Plan) สำหรับแผนก {r.DeptCode} เดือนนี้ — กรุณา Edit Plan ก่อน");

                    var week = await _s1context.TrnOTWeek
                        .FirstOrDefaultAsync(w => w.ot_month_id      == otMonth.ot_month_id
                                               && w.ot_week_no       == r.WeekNo
                                               && w.ot_week_isactive == true);
                    if (week == null)
                        return (false, $"ยังไม่มีแผนสัปดาห์ที่ {r.WeekNo} สำหรับแผนก {r.DeptCode} — กรุณา Edit Plan ก่อน");

                    resolved.Add((r, otMonth, week));
                }

                // 2. Process one month at a time — each affected month gets exactly one new
                //    TrnOTMonthVersion, even if several of its weeks are revised together.
                foreach (var monthGroup in resolved.GroupBy(x => x.month.ot_month_id))
                {
                    var otMonth = monthGroup.First().month;

                    var existingMonthVersions = await _s1context.TrnOTMonthVersion
                        .Where(v => v.ot_month_id == otMonth.ot_month_id
                                 && v.ot_month_version_iscurrent == true
                                 && v.ot_month_version_isactive  == true)
                        .ToListAsync();

                    int nextMonthVersionNo = (await _s1context.TrnOTMonthVersion
                        .Where(v => v.ot_month_id == otMonth.ot_month_id)
                        .Select(v => (int?)v.ot_month_version_no)
                        .MaxAsync() ?? 0) + 1;

                    foreach (var v in existingMonthVersions)
                    {
                        v.ot_month_version_iscurrent = false;
                        v.modified_by   = modifierName;
                        v.modified_date = now;
                    }

                    var newMonthVersion = new TrnOTMonthVersionModel
                    {
                        ot_month_id                = otMonth.ot_month_id,
                        ot_month_version_no        = nextMonthVersionNo,
                        ot_month_version_type      = "Revision",
                        ot_month_version_remark    = monthGroup.First().row.RevRemark,
                        ot_month_version_iscurrent = true,
                        ot_month_version_isactive  = true,
                        created_by                 = modifierName,
                        created_date               = now
                    };
                    _s1context.TrnOTMonthVersion.Add(newMonthVersion);
                    await _s1context.SaveChangesAsync(); // need its Id before attaching week versions

                    // All active weeks under this month — used to compute the month total below
                    var allWeeksForMonth = await _s1context.TrnOTWeek
                        .Where(w => w.ot_month_id == otMonth.ot_month_id && w.ot_week_isactive == true)
                        .ToListAsync();

                    var weekIds = allWeeksForMonth.Select(w => w.ot_week_id).ToList();
                    var currentWeekVersions = await _s1context.TrnOTWeekVersion
                        .Where(v => weekIds.Contains(v.ot_week_id)
                                 && v.ot_week_version_iscurrent == true
                                 && v.ot_week_version_isactive  == true)
                        .ToListAsync();

                    var editedByWeekId = monthGroup.ToDictionary(x => x.week.ot_week_id, x => x.row);

                    foreach (var (row, _, week) in monthGroup)
                    {
                        var existingWeekVersions = await _s1context.TrnOTWeekVersion
                            .Where(v => v.ot_week_id == week.ot_week_id
                                     && v.ot_week_version_iscurrent == true
                                     && v.ot_week_version_isactive  == true)
                            .ToListAsync();

                        int nextWeekVersionNo = (await _s1context.TrnOTWeekVersion
                            .Where(v => v.ot_week_id == week.ot_week_id)
                            .Select(v => (int?)v.ot_week_version_no)
                            .MaxAsync() ?? 0) + 1;

                        foreach (var v in existingWeekVersions)
                        {
                            v.ot_week_version_iscurrent = false;
                            v.modified_by   = modifierName;
                            v.modified_date = now;
                        }

                        _s1context.TrnOTWeekVersion.Add(new TrnOTWeekVersionModel
                        {
                            ot_week_id                   = week.ot_week_id,
                            ot_month_version_id          = newMonthVersion.ot_month_version_id,
                            ot_week_version_no           = nextWeekVersionNo,
                            ot_week_version_type         = "Revision",
                            ot_week_version_plan_man     = row.RevPlanMan,
                            ot_week_version_plan_manplan = row.RevPlanOtMan,
                            ot_week_version_plan_hours   = row.RevPlanHours,
                            ot_week_version_plan_amount  = row.RevPlanAmount,
                            ot_week_version_remark       = row.RevRemark,
                            ot_week_version_iscurrent    = true,
                            ot_week_version_isactive     = true,
                            created_by                   = modifierName,
                            created_date                 = now
                        });
                    }

                    await _s1context.SaveChangesAsync();

                    // 3. Recompute the month version's figures from every week's EFFECTIVE
                    //    current value — the value just saved for edited weeks, otherwise
                    //    that week's existing current revision, otherwise its plain Plan value.
                    //    Hrs/Baht sum across the weeks; Man / Man-Plan-OT must not, because
                    //    they are a headcount — a dept staffed 7 every week is 7 for the month,
                    //    not 28. The workbook says the same: the monthly Hrs/Baht are week
                    //    formulas while the monthly Man columns are typed in on their own.
                    int     lastMan = 0, lastOtMan = 0;
                    decimal totalHours = 0, totalAmount = 0;

                    foreach (var w in allWeeksForMonth.OrderBy(w => w.ot_week_no))
                    {
                        int     man, otMan;
                        decimal hours, amount;

                        if (editedByWeekId.TryGetValue(w.ot_week_id, out var editedRow))
                        {
                            man    = editedRow.RevPlanMan;
                            otMan  = editedRow.RevPlanOtMan;
                            hours  = editedRow.RevPlanHours;
                            amount = editedRow.RevPlanAmount;
                        }
                        else
                        {
                            var existing = currentWeekVersions.FirstOrDefault(v => v.ot_week_id == w.ot_week_id);
                            man    = existing?.ot_week_version_plan_man     ?? w.ot_week_plan_man     ?? 0;
                            otMan  = existing?.ot_week_version_plan_manplan ?? w.ot_week_plan_manplan ?? 0;
                            hours  = existing?.ot_week_version_plan_hours   ?? w.ot_week_plan_hours    ?? 0;
                            amount = existing?.ot_week_version_plan_amount  ?? w.ot_week_plan_amount   ?? 0;
                        }

                        // Last week that reports a headcount wins — mirrors LastWeekHeadcount.
                        if (man   != 0) lastMan   = man;
                        if (otMan != 0) lastOtMan = otMan;
                        totalHours  += hours;
                        totalAmount += amount;
                    }

                    newMonthVersion.ot_month_version_plan_man     = lastMan;
                    newMonthVersion.ot_month_version_plan_manplan = lastOtMan;
                    newMonthVersion.ot_month_version_plan_hours   = totalHours;
                    newMonthVersion.ot_month_version_plan_amount  = totalAmount;
                }

                await _s1context.SaveChangesAsync();
                return (true, "Revision saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
