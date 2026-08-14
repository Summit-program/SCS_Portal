using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    public class OtTableParams
    {
        public int Year  { get; set; }
        public int Month { get; set; }

        /// 1–4 = weekly | 0 = monthly summary | -1 = vs previous month
        public int Week  { get; set; }
    }

    public class OtTableResponse
    {
        public int  Year       { get; set; }
        public int  Month      { get; set; }
        public int  Week       { get; set; }

        public List<OtDeptRow> Rows { get; set; } = new();

        // ── Grand Totals ──────────────────────────────────────────────────────
        // Summed from the untruncated per-row decimals — the UI rounds only when it prints.
        public int     TotalPlanMan       { get; set; }
        public int     TotalPlanOtMan     { get; set; }
        public decimal TotalPlanHours     { get; set; }
        public decimal TotalPlanAmount    { get; set; }

        public int     TotalActualMan     { get; set; }
        public decimal TotalActualHrsPct  { get; set; }
        public decimal TotalActualHours   { get; set; }
        public decimal TotalActualAmount  { get; set; }
        public decimal TotalActualBahtPct { get; set; }

        // ── Monthly extras ───────────────────────────────────────────────────
        /// Sum of per-department AvgMan (Monthly tab only).
        public decimal TotalAvgMan        { get; set; }

        // ── vs Prev Month (week == -1) ────────────────────────────────────────
        public decimal TotalPrevHours     { get; set; }
        public decimal TotalPrevAmount    { get; set; }
        public decimal TotalDeltaHours    { get; set; }
        public decimal TotalDeltaHrsPct   { get; set; }
        public decimal TotalDeltaAmount   { get; set; }
        public decimal TotalDeltaAmtPct   { get; set; }

        // ── Week configs for tabs ─────────────────────────────────────────────
        public List<OtWeekConfigDto> WeekConfigs { get; set; } = new();

        public bool IsFrozen { get; set; }
    }

    public class OtDeptRow
    {
        public int    OtMonthId      { get; set; }
        public int?   OtWeekId       { get; set; }
        public string DeptCode       { get; set; } = string.Empty;
        public string DeptName       { get; set; } = string.Empty;
        public string GroupName      { get; set; } = string.Empty;

        // ── Plan ─────────────────────────────────────────────────────────────
        public int     PlanMan       { get; set; }
        public int     PlanOtMan     { get; set; }
        public decimal PlanHours     { get; set; }
        public decimal PlanAmount    { get; set; }

        // ── Actual ───────────────────────────────────────────────────────────
        public int     ActualMan      { get; set; }
        public decimal ActualHours    { get; set; }
        public decimal ActualAmount   { get; set; }

        // ── Computed % ───────────────────────────────────────────────────────
        public decimal ActualHrsPct   { get; set; }
        public decimal ActualBahtPct  { get; set; }

        // ── vs Prev Month ────────────────────────────────────────────────────
        public decimal PrevHours      { get; set; }
        public decimal PrevAmount     { get; set; }
        public decimal DeltaHours     { get; set; }
        public decimal DeltaHrsPct    { get; set; }
        public decimal DeltaAmount    { get; set; }
        public decimal DeltaAmtPct    { get; set; }

        // ── Comment Actual (Monthly Overview + Plan vs Revise tabs, HR-editable) ─
        public string? Remark         { get; set; }

        // ── Comment "<MON> vs <PREV> revised" (Monthly Overview, HR-editable) ────
        public string? RemarkCompare  { get; set; }

        // ── Comment (Weekly Wk1-4 tab, HR-editable) ──────────────────────────
        public string? WeekRemark     { get; set; }

        // ── Freeze ───────────────────────────────────────────────────────────
        public bool    IsFrozen       { get; set; }

        // ── Monthly extras ───────────────────────────────────────────────────
        /// Average Man across weeks (Monthly tab only).
        public decimal AvgMan         { get; set; }

        // ── Weeks breakdown (Monthly/vs summary) ─────────────────────────────
        public List<OtWeekConfigDto> WeekConfigs { get; set; } = new();
    }

    public partial class OtService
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

            // ── 3. Load previous month data (for vs-prev tab) ─────────────────
            var prevMonths = await _s1context.TrnOTMonth
                .AsNoTracking()
                .Where(m => m.ot_month_budget_year  == prevYear
                         && m.ot_month_budget_month == prevMonth
                         && m.ot_month_isactive == true)
                .ToDictionaryAsync(m => m.dept_cmb2code);

            // ── 4. Week configs — Accounting-owned, month-level (always 4 entries) ──
            var weekConfigs = await GetOtWeekConfigsAsync(p.Year, p.Month);

            // ── 5. Build rows ─────────────────────────────────────────────────
            var rows = new List<OtDeptRow>();

            // เรียงตาม dept_cmb2code เนื่องจากไม่มี group mapping แล้ว
            var orderedMonths = months
                .OrderBy(m => m.dept_cmb2code);

            foreach (var m in orderedMonths)
            {
                var deptWeeks = weeks.Where(w => w.ot_month_id == m.ot_month_id).ToList();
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
                    RemarkCompare = m.ot_month_remark_compare,
                    WeekRemark    = weekRemark,

                    IsFrozen      = m.ot_month_isfrozen == true,
                    // Stored, never computed — see TrnOTMonthModel.ot_month_avg_man.
                    AvgMan        = m.ot_month_avg_man ?? 0,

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
