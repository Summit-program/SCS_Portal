using SCS_Portal.Services.BudgetControl.Shared;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    /// <summary>
    /// Sale &amp; PD Plan — the budget-vs-actual worksheet, and the category/item master that
    /// defines its shape. Owns TrnBudgetMonth, TrnBudgetWeek, their version tables, and
    /// MasBudgetCategory / MasBudgetItem / MasBudgetItemRow / …RowMapping / …EditDept.
    /// </summary>
    public interface IPdPlanService
    {
        // ── Worksheet (budget-vs-actual) ──────────────────────────────────────
        Task<PdPlanResponse> GetPdPlanAsync(PdPlanParams p, string employeeId, bool canEditAllDepts = false);

        /// Inline Plan save (Before Revised + current-period Plan).
        Task<(bool success, string message)> SavePdPlanAsync(SavePdPlanRequest request, string employeeId, bool canEditAllDepts = false);

        /// Accounting-only Actual correction on a frozen month.
        Task<(bool success, string message)> SaveFrozenPdPlanActualAsync(SaveFrozenPdPlanActualRequest request, string employeeId, bool afAuth);

        // ── Freeze / Unfreeze (closes the period against further Odoo syncs) ──
        Task<(bool success, string message)> FreezePdPlanAsync(FreezeMonthRequest request, string employeeId);
        Task<(bool success, string message)> UnfreezePdPlanAsync(FreezeMonthRequest request, string employeeId);

        // ── Week Date Config (Accounting-owned, month-level) ──────────────────
        /// Always returns four entries (Wk1–Wk4); unconfigured weeks have null dates.
        Task<List<BudgetWeekConfigDto>> GetBudgetWeekConfigsAsync(int year, int month);
        Task<(bool success, string message)> SaveBudgetWeekConfigAsync(BudgetWeekConfigSaveRequest request, string employeeId);

        // ── Actual (weekly Sale Forecast sync from Odoo) ──────────────────────
        Task<PdPlanActualSyncResponse> SyncPdPlanActualAsync(int year, int month, string employeeId);

        // ── Worksheet master (categories, items, rows, Odoo wiring) ───────────
        Task<List<BudgetCategoryManagementModel>> GetBudgetCategoriesForManageAsync();
        Task<List<DeptDto>> GetPdPlanEditDepartmentsAsync();
        Task<(bool success, string message)> CreateBudgetCategoryAsync(string name, string? editDeptCode, string employeeId);
        Task<(bool success, string message)> CreateBudgetItemAsync(int categoryId, string name, List<string>? editDeptCodes, string employeeId);
        Task<(bool success, string message)> SaveBudgetCategorySettingsAsync(SaveBudgetCategorySettingsRequest request, string employeeId);
        Task<(bool success, string message)> RenameBudgetItemAsync(int itemId, string name, string employeeId);
        Task<(bool success, string message, List<BudgetItemRowConfig>? rows)> UpdateBudgetItemUnitsAsync(int itemId, List<BudgetItemRowConfig> rows, string employeeId);
        Task<(bool success, string message)> UpdateBudgetItemRowMappingAsync(UpdateBudgetItemRowMappingRequest request, string employeeId);
        Task<(bool success, string message)> DeleteBudgetItemAsync(int itemId, string employeeId);
    }
}
