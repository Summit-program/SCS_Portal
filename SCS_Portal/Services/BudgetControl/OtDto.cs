namespace SCS_Portal.Services.BudgetControl
{
    // ── Request DTOs ──────────────────────────────────────────────────────────

    public class OtTableParams
    {
        public int Year  { get; set; }
        public int Month { get; set; }

        /// 1–4 = weekly | 0 = monthly summary | -1 = vs previous month
        public int Week  { get; set; }
    }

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

    /// Inline weekly-tab Revise save — same key shape as OtWeekPlanSaveRow. Requires the
    /// week to already exist (Plan first) — never auto-creates.
    public class OtWeekReviseSaveRow
    {
        public int     Year          { get; set; }
        public int     Month         { get; set; }
        public string  DeptCode      { get; set; } = string.Empty;
        public int     WeekNo        { get; set; }
        public int     RevPlanMan    { get; set; }
        public int     RevPlanOtMan  { get; set; }
        public decimal RevPlanHours  { get; set; }
        public decimal RevPlanAmount { get; set; }
        public string? RevRemark     { get; set; }
    }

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

    /// Accounting-owned week date range for one (year, month, weekNo).
    public class OtWeekConfigSaveRow
    {
        public int       Year      { get; set; }
        public int       Month     { get; set; }
        public int       WeekNo    { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate   { get; set; }
    }

    /// Accounting "Set Weeks" payload. Carries the four week ranges plus the dashboard's
    /// full dept list (DeptCodes) so the save can auto-create placeholder month/week rows
    /// to hold the dates — week dates live on TrnOTWeek, so at least one row per dept must
    /// exist even before any department has entered a plan.
    public class OtWeekConfigSaveRequest
    {
        public int                     Year      { get; set; }
        public int                     Month     { get; set; }
        public List<OtWeekConfigSaveRow> Weeks   { get; set; } = new();
        public List<string>            DeptCodes { get; set; } = new();
    }

    public class OtFreezeRequest
    {
        public int Year  { get; set; }
        public int Month { get; set; }

        /// dept_cmb2code — empty = all depts for that period.
        public string? DeptCode { get; set; }
    }

    // ── Response DTOs ─────────────────────────────────────────────────────────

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

        public int     TotalRevPlanMan    { get; set; }
        public int     TotalRevPlanOtMan  { get; set; }
        public decimal TotalRevPlanHours  { get; set; }
        public decimal TotalRevPlanAmount { get; set; }

        // ── Revise (week-level, weekly tab only) ──────────────────────────────
        public int     TotalReviseMan     { get; set; }
        public int     TotalReviseOtMan   { get; set; }
        public decimal TotalReviseHours   { get; set; }
        public decimal TotalReviseAmount  { get; set; }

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

        // ── Revised Plan (latest version) ────────────────────────────────────
        public int?     RevPlanMan    { get; set; }
        public int?     RevPlanOtMan  { get; set; }
        public decimal? RevPlanHours  { get; set; }
        public decimal? RevPlanAmount { get; set; }
        public bool     HasRevision   { get; set; }

        // ── Revise (week-level, from TrnOTWeekVersion — weekly tab only) ─────
        public int?     ReviseMan       { get; set; }
        public int?     ReviseOtMan     { get; set; }
        public decimal? ReviseHours     { get; set; }
        public decimal? ReviseAmount    { get; set; }
        public bool     HasWeekRevision { get; set; }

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

    public class OtWeekConfigDto
    {
        public int       WeekNo      { get; set; }
        public DateTime? StartDate   { get; set; }
        public DateTime? EndDate     { get; set; }
        public string    Label       { get; set; } = string.Empty;   // e.g. "1–12 Jul"

        /// Inclusive day count of the range — 0 when the week hasn't been configured yet.
        public int       Days        { get; set; }
    }

    // ── OT Dept Group Mapping (admin) ───────────────────────────────────────────

    public class OtDeptGroupMappingDto
    {
        public int      Id            { get; set; }
        public string   DeptCmb2Code  { get; set; } = string.Empty;
        public string?  TigerDeptName { get; set; }
        public string   ShortName     { get; set; } = string.Empty;
        public string   GroupName     { get; set; } = string.Empty;
        public int      SortOrder     { get; set; }
        public bool     IsActive      { get; set; }
        public string?  CreatedBy     { get; set; }
        public DateTime CreatedDate   { get; set; }
        public string?  ModifiedBy    { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class OtPlanRevisionResponseDto
    {
        public bool HasInitial { get; set; }
        public bool HasRevision { get; set; }
        public List<OtPlanRevisionRowDto> InitialRows { get; set; } = new();
        public List<OtPlanRevisionRowDto> ReviseRows { get; set; } = new();
    }

    public class OtPlanRevisionRowDto
    {
        public string DeptCode { get; set; } = string.Empty;
        public int     PlanMan { get; set; }
        public int     PlanOtMan { get; set; }
        public decimal PlanHours { get; set; }
        public decimal PlanAmount { get; set; }
    }

}
