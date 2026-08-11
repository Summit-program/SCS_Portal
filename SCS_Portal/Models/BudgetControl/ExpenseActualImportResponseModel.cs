namespace SCS_Portal.Models.BudgetControl
{
    public class ExpenseActualImportResponseModel
    {
        // False when the sync aborted before touching TrnExpenses (Odoo returned no usable/mapped
        // data) — distinct from a normal run that legitimately updated 0 rows. The controller
        // reads this instead of hardcoding success:true.
        public bool Success { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int PreviewRowCount { get; set; }
        public int MappedRowCount { get; set; }
        public int UpdatedRowCount { get; set; }
        public int SkippedFrozenCount { get; set; }
        public int SkippedNotFoundCount { get; set; }
        public List<string> Messages { get; set; } = new();
    }
}