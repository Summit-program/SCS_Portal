using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<OtTableResponse> GetOtTableAsync(OtTableParams p)
        {
            // ── Determine previous month for vs-prev tab ───────────────────────
            int prevYear  = p.Month == 1 ? p.Year - 1 : p.Year;
            int prevMonth = p.Month == 1 ? 12           : p.Month - 1;

            // ── 1. Load all TrnOTMonth for current month ───────────────────────
            var months = await _s1context.TrnOTMonth
                .AsNoTracking()
                .Where(m => m.ot_month_budget_year  == p.Year
                         && m.ot_month_budget_month == p.Month
                         && m.ot_month_isactive == true)
                .ToListAsync();

            // ── 2. Load weeks for current month ───────────────────────────────
            var monthIds = months.Select(m => m.ot_month_id).ToList();

            var weeks = await _s1context.TrnOTWeek
                .AsNoTracking()
                .Where(w => monthIds.Contains(w.ot_month_id) && w.ot_week_isactive == true)
                .ToListAsync();

            // ── 2b. Load current week-level revisions (weekly tab only) ───────
            var weekIds = weeks.Select(w => w.ot_week_id).ToList();
            var weekVersions = (p.Week >= 1 && p.Week <= 4)
                ? await _s1context.TrnOTWeekVersion
                    .AsNoTracking()
                    .Where(v => weekIds.Contains(v.ot_week_id)
                             && v.ot_week_version_iscurrent == true
                             && v.ot_week_version_isactive  == true)
                    .ToListAsync()
                : new List<TrnOTWeekVersionModel>();

            // ── 3. Load current month versions ────────────────────────────────
            var monthVersions = await _s1context.TrnOTMonthVersion
                .AsNoTracking()
                .Where(v => monthIds.Contains(v.ot_month_id)
                         && v.ot_month_version_iscurrent == true
                         && v.ot_month_version_isactive  == true)
                .ToListAsync();

            // ── 4. Load previous month data (for vs-prev tab) ─────────────────
            var prevMonths = await _s1context.TrnOTMonth
                .AsNoTracking()
                .Where(m => m.ot_month_budget_year  == prevYear
                         && m.ot_month_budget_month == prevMonth
                         && m.ot_month_isactive == true)
                .ToDictionaryAsync(m => m.dept_cmb2code);

            // ── 5. Week configs — Accounting-owned, month-level (always 4 entries) ──
            var weekConfigs = await GetOtWeekConfigsAsync(p.Year, p.Month);

            // ── 6. Build rows ─────────────────────────────────────────────────
            var rows = new List<OtDeptRow>();

            // เรียงตาม dept_cmb2code เนื่องจากไม่มี group mapping แล้ว
            var orderedMonths = months
                .OrderBy(m => m.dept_cmb2code);

            foreach (var m in orderedMonths)
            {
                var deptWeeks = weeks.Where(w => w.ot_month_id == m.ot_month_id).ToList();
                var version   = monthVersions.FirstOrDefault(v => v.ot_month_id == m.ot_month_id);
                prevMonths.TryGetValue(m.dept_cmb2code, out var prevM);

                // Determine plan/actual from chosen tab
                int     planMan, planOtMan, actMan;
                decimal planHours, planAmount, actHours, actAmount;
                string? weekRemark = null;

                if (p.Week >= 1 && p.Week <= 4)
                {
                    // Weekly tab
                    var wk = deptWeeks.FirstOrDefault(w => w.ot_week_no == p.Week);
                    planMan    = wk?.ot_week_plan_man    ?? 0;
                    planOtMan  = wk?.ot_week_plan_manplan ?? 0;
                    planHours  = wk?.ot_week_plan_hours  ?? 0;
                    planAmount = wk?.ot_week_plan_amount  ?? 0;
                    actMan     = wk?.ot_week_actual_man   ?? 0;
                    actHours   = wk?.ot_week_actual_hours ?? 0;
                    actAmount  = wk?.ot_week_actual_amount ?? 0;
                    weekRemark = wk?.ot_week_remark;
                }
                else
                {
                    // Monthly / vs-prev tab — use TrnOTMonth totals
                    planMan    = m.ot_month_plan_man     ?? 0;
                    planOtMan  = m.ot_month_plan_manplan  ?? 0;
                    planHours  = m.ot_month_plan_hours   ?? 0;
                    planAmount = m.ot_month_plan_amount   ?? 0;
                    actMan     = m.ot_month_actual_man    ?? 0;
                    actHours   = m.ot_month_actual_hours  ?? 0;
                    actAmount  = m.ot_month_actual_amount ?? 0;
                }

                // Week-level revision (weekly tab only) — current TrnOTWeekVersion for the selected week
                TrnOTWeekVersionModel? weekVersion = null;
                if (p.Week >= 1 && p.Week <= 4)
                {
                    var selectedWeek = deptWeeks.FirstOrDefault(w => w.ot_week_no == p.Week);
                    if (selectedWeek != null)
                        weekVersion = weekVersions.FirstOrDefault(v => v.ot_week_id == selectedWeek.ot_week_id);
                }

                // Computed week weeks for monthly avg
                int weekCount = deptWeeks.Count(w => (w.ot_week_actual_man ?? 0) > 0);

                // Previous month figures
                decimal prevHours  = prevM?.ot_month_plan_hours  ?? 0m;
                decimal prevAmount = prevM?.ot_month_plan_amount  ?? 0m;
                decimal deltaHrs   = planHours - prevHours;
                decimal deltaAmt   = planAmount - prevAmount;

                var row = new OtDeptRow
                {
                    OtMonthId     = m.ot_month_id,
                    OtWeekId      = p.Week >= 1 && p.Week <= 4
                                      ? deptWeeks.FirstOrDefault(w => w.ot_week_no == p.Week)?.ot_week_id
                                      : null,
                    DeptCode      = m.dept_cmb2code,
                    // DeptName: ใช้ digit ที่ 3-4 ของ dept_cmb2code (Substring 2, 2)
                    // ตัวอย่าง: '03HR' → 'HR', '02AF' → 'AF'
                    DeptName      = m.dept_cmb2code.Length >= 4
                                      ? m.dept_cmb2code.Substring(2, 2)
                                      : m.dept_cmb2code,
                    // GroupName = "All" → ไม่จัดกลุ่ม แสดงเป็น flat list
                    GroupName     = "All",

                    PlanMan       = planMan,
                    PlanOtMan     = planOtMan,
                    PlanHours     = planHours,
                    PlanAmount    = planAmount,

                    RevPlanMan    = version?.ot_month_version_plan_man,
                    RevPlanOtMan  = version?.ot_month_version_plan_manplan,
                    RevPlanHours  = version?.ot_month_version_plan_hours,
                    RevPlanAmount = version?.ot_month_version_plan_amount,
                    HasRevision   = version != null,

                    ReviseMan       = weekVersion?.ot_week_version_plan_man,
                    ReviseOtMan     = weekVersion?.ot_week_version_plan_manplan,
                    ReviseHours     = weekVersion?.ot_week_version_plan_hours,
                    ReviseAmount    = weekVersion?.ot_week_version_plan_amount,
                    HasWeekRevision = weekVersion != null,

                    ActualMan     = actMan,
                    ActualHours   = actHours,
                    ActualAmount  = actAmount,
                    ActualHrsPct  = planHours  > 0 ? Math.Round(actHours  / planHours  * 100, 0) : 0,
                    ActualBahtPct = planAmount > 0 ? Math.Round(actAmount / planAmount * 100, 0) : 0,

                    PrevHours     = prevHours,
                    PrevAmount    = prevAmount,
                    DeltaHours    = deltaHrs,
                    DeltaHrsPct   = prevHours  > 0 ? Math.Round(deltaHrs  / prevHours  * 100, 0) : 0,
                    DeltaAmount   = deltaAmt,
                    DeltaAmtPct   = prevAmount > 0 ? Math.Round(deltaAmt / prevAmount * 100, 0)  : 0,

                    Remark        = m.ot_month_remark,
                    WeekRemark    = weekRemark,

                    IsFrozen      = m.ot_month_isfrozen == true,
                    AvgMan        = weekCount > 0 ? Math.Round((decimal)actMan / weekCount, 1) : 0,

                    WeekConfigs   = weekConfigs
                };

                rows.Add(row);
            }

            // ── 7. Grand Totals ───────────────────────────────────────────────
            decimal totalPlanHrs = rows.Sum(r => r.PlanHours);
            decimal totalPlanAmt = rows.Sum(r => r.PlanAmount);
            decimal totalActHrs  = rows.Sum(r => r.ActualHours);
            decimal totalActAmt  = rows.Sum(r => r.ActualAmount);
            decimal totalPrevHrs = rows.Sum(r => r.PrevHours);
            decimal totalPrevAmt = rows.Sum(r => r.PrevAmount);

            var response = new OtTableResponse
            {
                Year             = p.Year,
                Month            = p.Month,
                Week             = p.Week,
                Rows             = rows,
                WeekConfigs      = weekConfigs,
                IsFrozen         = rows.Any() && rows.All(r => r.IsFrozen),

                TotalPlanMan     = rows.Sum(r => r.PlanMan),
                TotalPlanOtMan   = rows.Sum(r => r.PlanOtMan),
                TotalPlanHours   = totalPlanHrs,
                TotalPlanAmount  = totalPlanAmt,

                TotalRevPlanMan    = rows.Sum(r => r.RevPlanMan    ?? r.PlanMan),
                TotalRevPlanOtMan  = rows.Sum(r => r.RevPlanOtMan  ?? r.PlanOtMan),
                TotalRevPlanHours  = rows.Sum(r => r.RevPlanHours  ?? r.PlanHours),
                TotalRevPlanAmount = rows.Sum(r => r.RevPlanAmount  ?? r.PlanAmount),

                TotalReviseMan     = rows.Sum(r => r.ReviseMan    ?? 0),
                TotalReviseOtMan   = rows.Sum(r => r.ReviseOtMan  ?? 0),
                TotalReviseHours   = rows.Sum(r => r.ReviseHours  ?? 0),
                TotalReviseAmount  = rows.Sum(r => r.ReviseAmount ?? 0),

                TotalActualMan    = rows.Sum(r => r.ActualMan),
                TotalActualHours  = totalActHrs,
                TotalActualAmount = totalActAmt,
                TotalActualHrsPct  = totalPlanHrs  > 0 ? Math.Round(totalActHrs  / totalPlanHrs  * 100, 0) : 0,
                TotalActualBahtPct = totalPlanAmt  > 0 ? Math.Round(totalActAmt / totalPlanAmt * 100, 0)   : 0,

                TotalAvgMan       = rows.Sum(r => r.AvgMan),

                TotalPrevHours    = totalPrevHrs,
                TotalPrevAmount   = totalPrevAmt,
                TotalDeltaHours   = totalPlanHrs - totalPrevHrs,
                TotalDeltaHrsPct  = totalPrevHrs  > 0 ? Math.Round((totalPlanHrs - totalPrevHrs) / totalPrevHrs  * 100, 0) : 0,
                TotalDeltaAmount  = totalPlanAmt - totalPrevAmt,
                TotalDeltaAmtPct  = totalPrevAmt  > 0 ? Math.Round((totalPlanAmt - totalPrevAmt) / totalPrevAmt * 100, 0)  : 0,
            };

            return response;
        }
    }
}
