namespace SCS_Portal.Services.BudgetControl.Expenses
{
    /// <summary>One expense row as the Create and Update operations accept it.</summary>
    public class TrnExpensesRequest
    {
        public int      expense_id          { get; set; }
        public int      expense_year        { get; set; }
        public int      expense_month       { get; set; }
        public int      map_gl_dept_id      { get; set; }
        public decimal  expense_plan        { get; set; }
        public decimal  expense_actual      { get; set; }
        public string?  expense_remark      { get; set; }
        public bool     expense_isactive    { get; set; } = true;
    }
}
