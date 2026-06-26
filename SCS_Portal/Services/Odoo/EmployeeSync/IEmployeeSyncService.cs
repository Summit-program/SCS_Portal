namespace SCS_Portal.Services.Odoo.EmployeeSync
{
    public interface IEmployeeSyncService
    {
        // Preview (read-only): both sync directions — to create (active in Tiger, missing from Odoo)
        // and to archive (active in Odoo, not active in Tiger). Matched on PersonCode == ssnid.
        Task<EmployeeSyncPreview> GetSyncPreviewAsync();

        // One-shot: recompute both directions and apply them — create missing + archive stale on Odoo.
        Task<SyncResult> SynchronizeAsync();
    }
}
