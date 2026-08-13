namespace SCS_Portal.Services.BudgetControl.Executive
{
    /// <summary>
    /// Executive Summary — the management read model over the PD Plan worksheet, comparing a
    /// month against a chosen previous one.
    /// </summary>
    /// <remarks>
    /// Owns no tables of its own: it asks <c>IPdPlanService</c> for both periods and derives
    /// every KPI, bar and table row from what comes back. Its own service because that derivation
    /// is a thousand lines of presentation rules that nothing else needs, and because keeping it
    /// out of PD Plan stops the worksheet from growing a second, report-shaped API.
    /// </remarks>
    public interface IExecutiveSummaryService
    {
        Task<ExecutiveSummaryResponse> GetExecutiveSummaryAsync(ExecutiveSummaryParams p, string employeeId);
    }
}
