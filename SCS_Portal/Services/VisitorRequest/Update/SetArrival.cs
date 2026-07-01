using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        public async Task<(bool success, string message)> SetArrivalAsync(int id, string status, string? note, string employeeCode)
        {
            status = (status ?? "").Trim().ToLowerInvariant();
            if (status != "arrived" && status != "no_show")
                return (false, "Arrival status must be 'arrived' or 'no_show'.");

            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "approved")
                    return (false, "Only approved requests can be checked in.");

                entry.visitor_request_arrival_status = status;
                entry.visitor_request_arrival_note   = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
                entry.modified_by   = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                entry.modified_date = DateTimeHelper.NowUnspecified;

                // arrival is a job-closure precondition — recompute in case the other parts are already done
                RecomputeJobStatus(entry);
                await _s1context.SaveChangesAsync();
                return (true, status == "arrived" ? "Marked as arrived." : "Marked as no-show.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
