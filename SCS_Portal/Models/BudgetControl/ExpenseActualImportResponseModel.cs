namespace SCS_Portal.Models.BudgetControl
{
    public class ExpenseActualImportResponseModel
    {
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