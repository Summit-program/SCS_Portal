namespace SCS_Portal.Services.BudgetControl
{
    public interface IBudgetControlService
    {
        // ── Expenses CRUD ─────────────────────────────────────────────────────────
        Task<(bool success, string message)> CreateExpenseAsync(TrnExpensesRequest request, string employee_id);
        Task<(bool success, string message)> UpdateExpenseAsync(TrnExpensesRequest request, string employee_id);
        Task<(bool success, string message)> DeleteExpenseAsync(int expense_id, string employee_id);

        // ── Expenses Table (report view) ──────────────────────────────────────────
        Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p);

        // ── Inline Comment ────────────────────────────────────────────────────────
        Task<(bool success, string message)> SaveRemarkAsync(int expenseId, string? remark, string employeeId);

        // ── Revisions & Freezing ──────────────────────────────────────────────────
        Task<(bool success, string message)> SaveRevisionsAsync(Dictionary<int, decimal> revisions, string employeeId);

        Task<(bool success, string message)> FreezeMonthAsync(int year, int month, string employeeId);

        // ── Account Code List ─────────────────────────────────────────────────────
        Task<List<string>> GetAccountCodesAsync();
        Task<ExpensesTableResponse> GetAccountCodesTableAsync(int year, int month);

        // ── Manage Account Codes (Accounting Only) ────────────────────────────────
        Task<List<MasMapGlDeptDto>> GetGlDeptMappingsAsync();
        Task<List<DeptDto>> GetTigerDepartmentsAsync();
        Task<(bool success, string message)> ToggleAccountCodeActiveAsync(string accountCode, bool isActive, string employeeId);
        Task<(bool success, string message)> CreateGlDeptMappingAsync(string accountCode, string deptCmb2Code, bool isActive, string employeeId);
        Task<(bool success, string message)> UpdateGlDeptMappingAsync(int id, string accountCode, string deptCmb2Code, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteGlDeptMappingAsync(int id, string employeeId);
    }

    // ── DTOs for Manage Account Codes ────────────────────────────────────────────
    public class MasMapGlDeptDto
    {
        public int MapGlDeptId { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string? DeptCmb2Code { get; set; }
        public string? DeptName { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? ModifiedBy { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class DeptDto
    {
        public string DeptCode { get; set; } = string.Empty;
        public string DeptName { get; set; } = string.Empty;
    }

    // ── Shared request DTO (used by Create / Update) ─────────────────────────────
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
