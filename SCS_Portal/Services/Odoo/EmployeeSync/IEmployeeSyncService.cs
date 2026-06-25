namespace SCS_Portal.Services.Odoo.EmployeeSync
{
    public interface IEmployeeSyncService
    {
        // Preview: active Tiger employees with no active Odoo hr.employee (matched on PersonCode == ssnid).
        Task<MissingEmployeesResult> GetMissingEmployeesAsync();

        // One-shot: recompute the missing list and create each on Odoo hr.employee.
        Task<CreateMissingResult> CreateMissingEmployeesAsync();
    }
}
