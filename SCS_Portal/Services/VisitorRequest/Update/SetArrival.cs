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

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now  = DateTimeHelper.NowUnspecified;

                entry.visitor_request_arrival_status = status;
                entry.visitor_request_arrival_note   = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
                entry.modified_by   = name;
                entry.modified_date = now;

                if (status == "no_show")
                {
                    // Visitor never came — the visit didn't happen, so safety and material become not-applicable.
                    // Void both and close the job so nothing lingers on the SHE / closure / material lists.
                    entry.visitor_request_safety_related       = false;
                    entry.visitor_request_safety_closed        = true;
                    entry.visitor_request_safety_closed_by     = name;
                    entry.visitor_request_safety_closed_time   = now;

                    entry.visitor_request_has_material_takeout = false;

                    // record the visit as closed (cancelled — it never happened) so the closure detail is coherent
                    entry.visitor_request_close_outcome        = "cancelled";
                    entry.visitor_request_closed_by            = name;
                    entry.visitor_request_closed_datetime      = now;

                    entry.visitor_request_job_status           = true;
                }
                else
                {
                    // arrival is a job-closure precondition — recompute in case the other parts are already done
                    RecomputeJobStatus(entry);
                }

                await _s1context.SaveChangesAsync();
                return (true, status == "arrived" ? "Marked as arrived." : "Marked as no-show — job closed.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
