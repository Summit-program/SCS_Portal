using SCS_Portal.Constants;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // §6.7 — User closes the visit job with an outcome. PARTIAL detail lives in arrival_note (Security's note).
        public async Task<(bool success, string message)> CloseVisitAsync(int id, string outcome, string employeeCode)
        {
            outcome = (outcome ?? "").Trim().ToLowerInvariant();
            if (outcome != "as_scheduled" && outcome != "partial" && outcome != "cancelled")
                return (false, "Outcome must be as_scheduled, partial, or cancelled.");

            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "approved")
                    return (false, "Only approved requests can be closed.");

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                entry.visitor_request_close_outcome     = outcome;
                entry.visitor_request_closed_by         = name;
                entry.visitor_request_closed_datetime   = now;
                entry.modified_by   = name;
                entry.modified_date = now;

                RecomputeJobStatus(entry);
                await _s1context.SaveChangesAsync();

                return (true, entry.visitor_request_job_status ? "Visit closed — job complete." : "Visit closed.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // §6.7 — a job is CLOSED only when every part that applies to it is done:
        //   arrival actioned  AND  visit closed  AND  safety reviewed & closed
        //   AND  (no OUT material OR returned & closed)  AND  (no IN material OR every IN item checked by the requester)
        // Safety reviews EVERY request (related or not), so closure always requires an explicit safety close —
        // consistent with the SHE Open/Closed tabs and the Safety-pending badge, which both key off safety_closed.
        private void RecomputeJobStatus(TrnVisitorRequestModel e)
        {
            bool arrivalDone = !string.IsNullOrEmpty(e.visitor_request_arrival_status)
                               && e.visitor_request_arrival_status != "pending";
            bool visitClosed = !string.IsNullOrEmpty(e.visitor_request_close_outcome);
            bool safetyOk    = e.visitor_request_safety_closed;

            // Tracking query → reflects any material changes made earlier in the same unit of work.
            var mats = _s1context.TrnVisitorMaterial
                .Where(m => m.visitor_request_id == e.visitor_request_id)
                .ToList();
            bool hasOut = mats.Any(m => m.visitor_material_direction == "out");
            bool hasIn  = mats.Any(m => m.visitor_material_direction == "in");
            bool outOk  = !hasOut || e.visitor_request_material_returned_closed;
            bool inOk   = !hasIn  || mats.Where(m => m.visitor_material_direction == "in")
                                         .All(m => !string.IsNullOrEmpty(m.visitor_material_out_status));

            e.visitor_request_job_status = arrivalDone && visitClosed && safetyOk && outOk && inOk;
        }
    }
}
