using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // §6.9 — User closes the material take-out once every item is back. Marks all items returned, then closes.
        public async Task<(bool success, string message)> CloseMaterialReturnAsync(int id, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "approved")
                    return (false, "Only approved requests can be processed.");
                if (!entry.visitor_request_has_material_takeout)
                    return (false, "This request has no material take-out.");

                var now = DateTimeHelper.NowUnspecified;

                var items = await _s1context.TrnVisitorMaterial
                    .Where(m => m.visitor_request_id == id && !m.visitor_material_is_returned)
                    .ToListAsync();
                foreach (var m in items)
                {
                    m.visitor_material_is_returned = true;
                    m.visitor_material_actual_return_datetime = now;
                }

                entry.visitor_request_material_returned_closed = true;
                entry.modified_by   = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                entry.modified_date = now;

                RecomputeJobStatus(entry);
                await _s1context.SaveChangesAsync();

                return (true, entry.visitor_request_job_status ? "Material returned — job complete." : "Material returned.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
