namespace SCS_Portal.Services.BudgetControl.Ot
{
    /// <summary>
    /// OT Dashboard — the overtime plan/actual worksheet, keyed by department and month.
    /// Owns TrnOTMonth and TrnOTWeek and nothing else; no other Budget Control feature reads
    /// or writes those two tables, which is why this is a service of its own rather than a
    /// section of the module-wide one.
    /// </summary>
    public interface IOtService
    {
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

        // ── OT Import (budget workbook, "OT yy" sheet) ────────────────────────
        Task<(bool success, OtImportPreview? preview, string message)> PreviewOtImportAsync(IFormFile file, int year, int month);
        Task<(bool success, string message)> ConfirmOtImportAsync(OtImportPreview preview, string employeeId);

        // ── OT Freeze / UnFreeze ──────────────────────────────────────────────
        Task<(bool success, string message)> FreezeOtAsync(OtFreezeRequest request, string employeeId);
        Task<(bool success, string message)> UnFreezeOtAsync(OtFreezeRequest request, string employeeId);
    }
}
