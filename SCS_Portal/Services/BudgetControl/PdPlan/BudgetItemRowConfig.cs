namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    // One PD Plan worksheet row belonging to a single MasBudgetItem, stored in
    // MasBudgetItemRow. An item with N active records renders N rows. R is load-bearing:
    // the KPI strip and live % Plan recompute on PDPlan.cshtml look rows up by exact R value,
    // so it must never be regenerated for existing rows, only assigned fresh for newly added
    // ones. Nullable because the legacy sheet genuinely uses negative R on some header rows
    // (e.g. -33) — null, not "<= 0", is the "no pinned R yet" sentinel.
    public class BudgetItemRowConfig
    {
        public string Unit { get; set; } = string.Empty;
        public string Kind { get; set; } = "data";
        public string? Color { get; set; }
        public int Indent { get; set; }
        public int? R { get; set; }
        public int? RowId { get; set; }
        public string? ActualSourceType { get; set; }
        public List<string> MappingCodes { get; set; } = new();
        public bool IsCalculated { get; set; }
    }
}
