using SCS_Portal.Constants;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // §6.7 — User closes the visit job with an outcome. PARTIAL detail lives in arrival_note (Security's note).
        // notify = true → the visit was already announced on LINE and is now cancelled, so recipients must be
        //   told. LINE is sent here; the controller sends the email. (Same contract as CancelAsync.)
        public async Task<(bool success, string message, bool notify)> CloseVisitAsync(int id, string outcome, string employeeCode)
        {
            outcome = (outcome ?? "").Trim().ToLowerInvariant();
            if (outcome != "as_scheduled" && outcome != "partial" && outcome != "cancelled")
                return (false, "Outcome must be as_scheduled, partial, or cancelled.", false);

            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.", false);
                if (entry.visitor_request_status != "approved")
                    return (false, "Only approved requests can be closed.", false);

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                entry.modified_by   = name;
                entry.modified_date = now;

                var notify = false;

                if (outcome == "cancelled")
                {
                    // Visit cancelled — it didn't happen, so the REQUEST is cancelled, exactly like a cancel
                    // from the approval pages. Setting the status (not just the outcome) is what keeps it out
                    // of the LINE digest and off every approved-only work list — those all select on status.
                    // Only an already-announced visit needs a cancellation notice: LINE went out for it and
                    // the visit date hasn't passed yet.
                    notify = entry.visitor_request_is_notified_line
                             && entry.visitor_request_visit_date >= DateOnly.FromDateTime(now);

                    entry.visitor_request_status = "cancelled";
                    VoidAndCloseJob(entry, name, now);
                }
                else
                {
                    entry.visitor_request_close_outcome   = outcome;
                    entry.visitor_request_closed_by       = name;
                    entry.visitor_request_closed_datetime = now;
                    RecomputeJobStatus(entry);
                }

                await _s1context.SaveChangesAsync();

                if (notify)
                    await _digest.SendCancellationAsync(id);   // LINE (best-effort within the service)

                var message = outcome == "cancelled"
                    ? "Visit cancelled — the request has been moved to Cancelled."
                    : entry.visitor_request_job_status ? "Visit closed — job complete." : "Visit closed.";

                return (true, message, notify);
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message, false);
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

        // Visit didn't happen (arrival no-show, or a cancelled close): void safety + material, record the
        // arrival as no-show and the visit cancelled, and close the job completely so nothing lingers on
        // the arrival / SHE / material work lists. Shared by SetArrivalAsync, CloseVisitAsync and CancelAsync.
        // Deliberately does NOT touch visitor_request_status — that's the caller's call. A cancel sets it to
        // "cancelled"; a no-show stays "approved" (the visit was on, the visitor just never turned up, and
        // that's a different fact for reporting than a cancellation).
        private void VoidAndCloseJob(TrnVisitorRequestModel e, string name, DateTime now)
        {
            e.visitor_request_arrival_status = "no_show";

            e.visitor_request_safety_related     = false;
            e.visitor_request_safety_closed      = true;
            e.visitor_request_safety_closed_by   = name;
            e.visitor_request_safety_closed_time = now;

            e.visitor_request_has_material_takeout = false;

            e.visitor_request_close_outcome   = "cancelled";
            e.visitor_request_closed_by       = name;
            e.visitor_request_closed_datetime = now;

            e.visitor_request_job_status = true;
        }
    }
}
