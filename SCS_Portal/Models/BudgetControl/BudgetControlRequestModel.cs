namespace SCS_Portal.Models.BudgetControl
{
    public class SaveRemarkRequest
    {
        public int ExpenseId { get; set; }
        public string? Remark { get; set; }
    }

    public class SaveRevisionsRequest
    {
        public Dictionary<int, decimal> Revisions { get; set; } = new();
        public Dictionary<int, string?> Remarks { get; set; } = new();
    }

    public class FreezeMonthRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }

    public class ImportExpenseActualRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }
}