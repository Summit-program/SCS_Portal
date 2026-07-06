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

    public class OtPlanSaveRow
    {
        public int     OtMonthId     { get; set; }
        public int     WeekNo        { get; set; }
        public DateTime? StartDate   { get; set; }
        public DateTime? EndDate     { get; set; }
        public int     PlanMan       { get; set; }
        public int     PlanOtMan     { get; set; }
        public int     PlanHours     { get; set; }
        public decimal PlanAmount    { get; set; }
    }

    public class OtActualSaveRow
    {
        public int     OtWeekId      { get; set; }
        public int     ActualMan     { get; set; }
        public int     ActualHours   { get; set; }
        public decimal ActualAmount  { get; set; }
    }

    public class OtMonthActualSaveRow
    {
        public int     OtMonthId     { get; set; }
        public int     ActualMan     { get; set; }
        public int     ActualHours   { get; set; }
        public decimal ActualAmount  { get; set; }
    }

    public class OtReviseRequest
    {
        public int     OtMonthId         { get; set; }
        public int     RevPlanMan        { get; set; }
        public int     RevPlanOtMan      { get; set; }
        public int     RevPlanHours      { get; set; }
        public decimal RevPlanAmount     { get; set; }
        public string? RevRemark         { get; set; }

        /// Week revisions under this month revision.
        public List<OtWeekReviseRow> WeekRevisions { get; set; } = new();
    }

    public class OtWeekReviseRow
    {
        public int     OtWeekId          { get; set; }
        public int     RevPlanMan        { get; set; }
        public int     RevPlanOtMan      { get; set; }
        public int     RevPlanHours      { get; set; }
        public decimal RevPlanAmount     { get; set; }
        public string? RevRemark         { get; set; }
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
        public int     TotalPlanMan       { get; set; }
        public int     TotalPlanOtMan     { get; set; }
        public int     TotalPlanHours     { get; set; }
        public decimal TotalPlanAmount    { get; set; }

        public int     TotalRevPlanMan    { get; set; }
        public int     TotalRevPlanOtMan  { get; set; }
        public int     TotalRevPlanHours  { get; set; }
        public decimal TotalRevPlanAmount { get; set; }

        public int     TotalActualMan     { get; set; }
        public decimal TotalActualHrsPct  { get; set; }
        public int     TotalActualHours   { get; set; }
        public decimal TotalActualAmount  { get; set; }
        public decimal TotalActualBahtPct { get; set; }

        // ── vs Prev Month (week == -1) ────────────────────────────────────────
        public int     TotalPrevHours     { get; set; }
        public decimal TotalPrevAmount    { get; set; }
        public int     TotalDeltaHours    { get; set; }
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
        public int     PlanHours     { get; set; }
        public decimal PlanAmount    { get; set; }

        // ── Revised Plan (latest version) ────────────────────────────────────
        public int?     RevPlanMan    { get; set; }
        public int?     RevPlanOtMan  { get; set; }
        public int?     RevPlanHours  { get; set; }
        public decimal? RevPlanAmount { get; set; }
        public bool     HasRevision   { get; set; }

        // ── Actual ───────────────────────────────────────────────────────────
        public int     ActualMan      { get; set; }
        public int     ActualHours    { get; set; }
        public decimal ActualAmount   { get; set; }

        // ── Computed % ───────────────────────────────────────────────────────
        public decimal ActualHrsPct   { get; set; }
        public decimal ActualBahtPct  { get; set; }

        // ── vs Prev Month ────────────────────────────────────────────────────
        public int     PrevHours      { get; set; }
        public decimal PrevAmount     { get; set; }
        public int     DeltaHours     { get; set; }
        public decimal DeltaHrsPct    { get; set; }
        public decimal DeltaAmount    { get; set; }
        public decimal DeltaAmtPct    { get; set; }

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
        public int       OtWeekId    { get; set; }
        public int       WeekNo      { get; set; }
        public DateTime? StartDate   { get; set; }
        public DateTime? EndDate     { get; set; }
        public string    Label       { get; set; } = string.Empty;   // e.g. "1–12 Jul"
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
        public int PlanMan { get; set; }
        public int PlanOtMan { get; set; }
        public int PlanHours { get; set; }
        public decimal PlanAmount { get; set; }
    }

    public class OtPlanRevisionSaveRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string Type { get; set; } = string.Empty;
        public List<OtPlanRevisionRowDto> Rows { get; set; } = new();
    }
}
