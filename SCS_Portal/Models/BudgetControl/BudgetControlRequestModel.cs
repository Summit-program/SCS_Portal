namespace SCS_Portal.Models.BudgetControl
{
    public class ImportExpenseActualRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }
    public class SaveRemarkRequest
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public string? Remark { get; set; }
    }
    public class SaveFrozenActualRequest
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public decimal Actual { get; set; }
    }
    public class SaveRevisionsRequest
    {
        public List<RevisionSaveItem> RevisionItems { get; set; } = new();
        public Dictionary<int, decimal>? BudgetPlans { get; set; }
    }
    public class RevisionSaveItem
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public decimal Amount { get; set; }
        public string? Remark { get; set; }
    }
    public class FreezeMonthRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }
    public class ExpensePlanFreezeRequest
    {
        public int Year { get; set; }
        public bool IsPlanFrozen { get; set; }
    }
    public class SummarizeCommentRequest
    {
        public string Comment { get; set; } = string.Empty;
        public string? CommentType { get; set; }
    }

    public class SummarizeCommentResponse
    {
        public bool Success { get; set; }
        public string? Summary { get; set; }
        public string? Message { get; set; }
    }
}
