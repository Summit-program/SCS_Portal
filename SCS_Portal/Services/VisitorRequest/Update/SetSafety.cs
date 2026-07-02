using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // §6.8 — SHE flags whether the visit is safety-related, records what was done, and may close it.
        public async Task<(bool success, string message)> SetSafetyAsync(int id, bool safetyRelated, string? actionsNote, bool safetyClosed, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "approved")
                    return (false, "Only approved requests can be processed.");

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                entry.visitor_request_safety_related      = safetyRelated;
                entry.visitor_request_safety_actions_note = string.IsNullOrWhiteSpace(actionsNote) ? null : actionsNote.Trim();

                // Honor the "Safety closed" checkbox regardless of related/not-related:
                // the SHE Open/Closed tabs key off safety_closed alone, so a not-related
                // request must still be closable by ticking the box.
                if (safetyClosed)
                {
                    entry.visitor_request_safety_closed      = true;
                    entry.visitor_request_safety_closed_by   = name;
                    entry.visitor_request_safety_closed_time = now;
                }
                else
                {
                    entry.visitor_request_safety_closed      = false;
                    entry.visitor_request_safety_closed_by   = null;   // clear stale close info on reopen
                    entry.visitor_request_safety_closed_time = null;
                }

                entry.modified_by   = name;
                entry.modified_date = now;

                RecomputeJobStatus(entry);
                await _s1context.SaveChangesAsync();

                return (true, "Safety saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // §6.8 — SHE closes the safety part once the standard safety actions are done.
        public async Task<(bool success, string message)> CloseSafetyAsync(int id, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "approved")
                    return (false, "Only approved requests can be processed.");
                if (!entry.visitor_request_safety_related)
                    return (false, "This request is not marked safety-related.");

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                entry.visitor_request_safety_closed      = true;
                entry.visitor_request_safety_closed_by   = name;
                entry.visitor_request_safety_closed_time = now;
                entry.modified_by   = name;
                entry.modified_date = now;

                RecomputeJobStatus(entry);
                await _s1context.SaveChangesAsync();

                return (true, entry.visitor_request_job_status ? "Safety closed — job complete." : "Safety closed.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
