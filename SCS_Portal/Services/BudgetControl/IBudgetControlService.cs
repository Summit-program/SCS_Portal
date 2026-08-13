using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public interface IBudgetControlService
    {
        // ── Expenses CRUD ─────────────────────────────────────────────────────────
        Task<(bool success, string message)> CreateExpenseAsync(TrnExpensesRequest request, string employee_id);
        Task<(bool success, string message)> UpdateExpenseAsync(TrnExpensesRequest request, string employee_id);
        Task<(bool success, string message)> DeleteExpenseAsync(int expense_id, string employee_id);

        // ── Expenses Table (report view) ──────────────────────────────────────────
        Task<List<DeptDto>> GetExpensesPageDataAsync();
        Task<ExpensesTableResponse> GetExpensesTableAsync(ExpensesTableParams p);
        Task<(byte[] bytes, string fileName)> ExportExpensesAsync(ExpensesExportParams p);

        // ── Budget Control version history (Expense and PD Plan only) ─────────
        Task<BudgetHistoryResponse> GetBudgetHistoryAsync(BudgetHistoryParams p, string employeeId, bool afAuth);

        // ── GL Group Summary (company-wide rollup by Odoo GL group) ───────────────
        Task<GlGroupSummaryResponse> GetGlGroupSummaryAsync(GlGroupSummaryParams p);

        // ── Inline Comment ────────────────────────────────────────────────────────
        Task<(bool success, string message)> SaveRemarkAsync(int expenseId, int mapGlDeptId, int year, int month, string? remark, string employeeId, bool afAuth);
        Task<(bool success, string message)> SaveFrozenActualAsync(int expenseId, int mapGlDeptId, int year, int month, decimal actual, string employeeId, bool afAuth);

        // ── Revisions & Freezing ──────────────────────────────────────────────────
        Task<(bool success, string message)> SaveRevisionsAsync(List<RevisionSaveItem> revisionItems, string employeeId, bool afAuth, Dictionary<int, decimal>? budgetPlans = null);

        Task<(bool success, string message)> FreezeMonthAsync(int year, int month, string employeeId);
        Task<(bool success, string message)> UnfreezeMonthAsync(int year, int month, string employeeId);
        Task<bool> IsExpenseMonthFrozenAsync(int year, int month);

        // ── Expense Plan (annual plan grid) ───────────────────────────────────────
        Task<ExpensesPlanResponse> GetExpensesPlanAsync(ExpensesPlanParams p);
        Task<(bool success, string message)> CreateExpensesPlanAsync(CreateExpensesPlan request, string employeeId);
        Task<bool> IsExpensePlanFrozenAsync(int year);
        Task<(bool success, string message)> SetExpensePlanFreezeAsync(int year, bool isPlanFrozen, string employeeId, bool afAuth);

        // ── Sale & PD Plan (budget-vs-actual worksheet) ───────────────────────
        Task<PdPlanResponse> GetPdPlanAsync(PdPlanParams p, string employeeId, bool canEditAllDepts = false);

        // ── PD Plan Freeze / Unfreeze (closes the period against further Odoo syncs) ──
        Task<(bool success, string message)> FreezePdPlanAsync(FreezeMonthRequest request, string employeeId);
        Task<(bool success, string message)> UnfreezePdPlanAsync(FreezeMonthRequest request, string employeeId);

        // ── Executive Summary (rollup of PD Plan across current & previous month) ──
        Task<ExecutiveSummaryResponse> GetExecutiveSummaryAsync(ExecutiveSummaryParams p, string employeeId);

        // ── Sale & PD Plan — inline Plan save (Before Revised + current-period Plan) ──
        Task<(bool success, string message)> SavePdPlanAsync(SavePdPlanRequest request, string employeeId, bool canEditAllDepts = false);

        // ── Sale & PD Plan — Accounting-only Actual correction on a frozen month ──
        Task<(bool success, string message)> SaveFrozenPdPlanActualAsync(SaveFrozenPdPlanActualRequest request, string employeeId, bool afAuth);

        // ── Sale & PD Plan Week Date Config (Accounting-owned, month-level) ───
        /// Always returns four entries (Wk1–Wk4); unconfigured weeks have null dates.
        Task<List<BudgetWeekConfigDto>> GetBudgetWeekConfigsAsync(int year, int month);
        Task<(bool success, string message)> SaveBudgetWeekConfigAsync(BudgetWeekConfigSaveRequest request, string employeeId);

        // ── Expense Actual (import from Odoo analytic lines) ──────────────────────
        Task<List<ExpenseActualPreviewRow>> PreviewExpenseActualAsync(int year, int month);
        Task<ExpenseActualImportResponseModel> ImportExpenseActualAsync(int year, int month, string employeeId);

        // ── Expense Plan (department workbook preview; no database writes) ───────
        Task<(bool success, ExpensePlanImportPreview? preview, string message)> PreviewExpensePlanImportAsync(IFormFile file, int year, string employeeId, List<int>? months);
        Task<(bool success, string message)> ConfirmExpensePlanImportAsync(IFormFile file, int year, string employeeId, List<ExpensePlanImportCommentInput>? comments, List<int>? months);

        // ── PD Plan Actual (weekly Sale Forecast sync from Odoo) ───────────────
        Task<PdPlanActualSyncResponse> SyncPdPlanActualAsync(int year, int month, string employeeId);
        Task<(bool success, string message)> BootstrapPdPlanWorksheetAsync(string employeeId);

        // ── Account Code List ─────────────────────────────────────────────────────
        Task<List<string>> GetAccountCodesAsync();
        Task<ExpensesTableResponse> GetAccountCodesTableAsync(int year, int month);

        // ── Manage Account Codes (Accounting Only) ────────────────────────────────
        Task<List<MasMapGlDeptDto>> GetGlDeptMappingsAsync();
        Task<List<DeptDto>> GetTigerDepartmentsAsync();
        Task<(bool success, string message)> ToggleAccountCodeActiveAsync(string accountCode, bool isActive, string employeeId);
        Task<(bool success, string message)> ToggleMappingActiveAsync(int mapGlDeptId, bool isActive, string employeeId);
        Task<GlMappingUsageResponse> GetGlMappingUsageAsync(GlMappingUsageParams p);
        Task<(bool success, string message)> CreateGlDeptMappingAsync(string accountCode, string deptCmb2Code, bool isActive, string employeeId);
        Task<(bool success, string message)> UpdateGlDeptMappingAsync(int id, string accountCode, string deptCmb2Code, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteGlDeptMappingAsync(int id, string employeeId);

        // ── OT Table ──────────────────────────────────────────────────────────
        /// week: 1–4 = weekly | 0 = monthly summary | -1 = vs previous month
        Task<OtTableResponse> GetOtTableAsync(OtTableParams p);

        // ── OT Week Date Config (Accounting-owned, month-level) ───────────────
        /// Always returns four entries (Wk1–Wk4); unconfigured weeks have null dates.
        Task<List<OtWeekConfigDto>> GetOtWeekConfigsAsync(int year, int month);
        Task<(bool success, string message)> SaveOtWeekConfigAsync(OtWeekConfigSaveRequest request, string employeeId);

        // ── OT Plan (inline weekly-tab save, auto-creates month/week) ─────────
        Task<(bool success, string message)> SaveOtWeekPlanAsync(List<OtWeekPlanSaveRow> rows, string employeeId);

        // ── OT Actual ─────────────────────────────────────────────────────────
        Task<(bool success, string message)> SaveOtWeekActualAsync(List<OtActualSaveRow> rows, string employeeId);
        Task<(bool success, string message)> SaveOtMonthActualAsync(OtMonthActualSaveRow row, string employeeId);

        // ── OT Comment Actual (Monthly Overview, autosave) ────────────────────
        Task<(bool success, string message)> SaveOtMonthRemarkAsync(OtMonthRemarkSaveRow row, string employeeId);

        // ── OT Comment (Weekly Wk1-4 tab, autosave, auto-creates month/week) ──
        Task<(bool success, string message)> SaveOtWeekRemarkAsync(OtWeekRemarkSaveRow row, string employeeId);

        // ── OT Revise (inline weekly-tab save — never auto-creates) ───────────

        // ── OT Import (budget workbook, "OT yy" sheet) ────────────────────────
        Task<(bool success, OtImportPreview? preview, string message)> PreviewOtImportAsync(IFormFile file, int year, int month);
        Task<(bool success, string message)> ConfirmOtImportAsync(OtImportPreview preview, string employeeId);

        // ── OT Freeze / UnFreeze ──────────────────────────────────────────────
        Task<(bool success, string message)> FreezeOtAsync(OtFreezeRequest request, string employeeId);
        Task<(bool success, string message)> UnFreezeOtAsync(OtFreezeRequest request, string employeeId);

        // ── OT Dept Group Mapping (admin) ─────────────────────────────────────
        Task<List<OtDeptGroupMappingDto>> GetOtDeptGroupMappingsAsync();
        Task<(bool success, string message)> CreateOtDeptGroupMappingAsync(string deptCmb2Code, string shortName, string groupName, int sortOrder, bool isActive, string employeeId);
        Task<(bool success, string message)> UpdateOtDeptGroupMappingAsync(int id, string deptCmb2Code, string shortName, string groupName, int sortOrder, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteOtDeptGroupMappingAsync(int id, string employeeId);
        Task<(bool success, string message)> ToggleOtDeptGroupActiveAsync(int id, bool isActive, string employeeId);

        // ── Budget Category ─────────────────────────────────────
        Task<List<BudgetCategoryManagementModel>> GetBudgetCategoriesForManageAsync();
        Task<List<DeptDto>> GetPdPlanEditDepartmentsAsync();
        Task<(bool success, string message)> CreateBudgetCategoryAsync(string name, string? editDeptCode, string employeeId);
        Task<(bool success, string message)> CreateBudgetItemAsync(int categoryId, string name, List<string>? editDeptCodes, string employeeId);
        Task<(bool success, string message)> SaveBudgetCategorySettingsAsync(SaveBudgetCategorySettingsRequest request,string employeeId);
        Task<(bool success, string message)> RenameBudgetItemAsync(int itemId, string name, string employeeId);
        Task<(bool success, string message, List<BudgetItemRowConfig>? rows)> UpdateBudgetItemUnitsAsync(int itemId, List<BudgetItemRowConfig> rows, string employeeId);
        Task<(bool success, string message)> UpdateBudgetItemRowMappingAsync(UpdateBudgetItemRowMappingRequest request, string employeeId);
        Task<(bool success, string message)> DeleteBudgetItemAsync(int itemId, string employeeId);

        // ── Person department (ใช้ scope ข้อมูลรายแผนกเท่านั้น — สิทธิ์ Accounting มาจาก
        //    permission code BudgetControl.AFAuth ที่ controller อ่านด้วย HasPermission) ──
        Task<(string? DeptCode, string? DeptName, string? DeptNameE)> GetPersonDeptCodeAsync(string employeeId);
    }

    // ── DTOs for Manage Account Codes ────────────────────────────────────────────
    public class MasMapGlDeptDto
    {
        public int MapGlDeptId { get; set; }
        public string AccountCode { get; set; } = string.Empty;

        // English description from Odoo (falls back to AccountCode when Odoo has no match)
        public string AccountDescription { get; set; } = string.Empty;

        // Thai description from Odoo
        public string AccountDescriptionTh { get; set; } = string.Empty;

        public string? DeptCmb2Code { get; set; }
        public string? DeptName { get; set; }
        public string? DeptNameE { get; set; }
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
        public string DeptNameE { get; set; } = string.Empty;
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
