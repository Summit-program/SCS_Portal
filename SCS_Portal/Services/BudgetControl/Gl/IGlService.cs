using SCS_Portal.Services.BudgetControl.GlAccount;
namespace SCS_Portal.Services.BudgetControl.Gl
{
    /// <summary>
    /// GL Management — the portal's own record of which GL account belongs to which department
    /// (MasMapGlDept), plus the Tiger HR department list the mapping screen picks from.
    /// </summary>
    /// <remarks>
    /// Master data only. The reports that group expenses BY GL — the account-code table, the GL
    /// group summary, the mapping-usage count — read TrnExpense and belong to Expenses, not
    /// here, even though the GL Management screen shows one of them.
    /// Odoo-side account descriptions live in <see cref="IGlAccountService"/>.
    /// </remarks>
    public interface IGlService
    {
        // ── Account Code List ─────────────────────────────────────────────────
        Task<List<string>> GetAccountCodesAsync();

        // ── Manage Account Codes (Accounting Only) ────────────────────────────
        Task<List<MasMapGlDeptDto>> GetGlDeptMappingsAsync();
        Task<List<GlAccountGroupDto>> GetGlAccountGroupsAsync();
        Task<List<DeptDto>> GetTigerDepartmentsAsync();
        Task<(bool success, string message)> ToggleAccountCodeActiveAsync(string accountCode, bool isActive, string employeeId);
        Task<(bool success, string message)> ToggleMappingActiveAsync(int mapGlDeptId, bool isActive, string employeeId);
        Task<(bool success, string message)> CreateGlDeptMappingAsync(string accountCode, string deptCmb2Code, bool isActive, string employeeId);
        Task<(bool success, string message)> UpdateGlDeptMappingAsync(int id, string accountCode, string deptCmb2Code, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteGlDeptMappingAsync(int id, string employeeId);
    }
}
