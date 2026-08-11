using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // Cancel an active request (pending/approved) while the visit window has not yet ended.
        // notify = true → the request was already announced (approved, visit today, after 08:00),
        //   so recipients must be told it's cancelled. LINE is sent here; the controller sends the email.
        public async Task<(bool success, string message, bool notify)> CancelAsync(int id, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.", false);
                if (entry.visitor_request_status != "pending" && entry.visitor_request_status != "approved")
                    return (false, "Only pending or approved requests can be cancelled.", false);
                if (!CanModify(entry))
                    return (false, "The visit period has passed; this request can no longer be cancelled.", false);

                var now = DateTimeHelper.NowUnspecified;
                var today = DateOnly.FromDateTime(now);

                // Only already-announced visits need a cancellation notice: approved + today + after the
                // digest round (RunTime), i.e. the morning digest already went out with this visit in it.
                var notify = entry.visitor_request_status == "approved"
                             && entry.visitor_request_visit_date == today
                             && now.TimeOfDay > _digest.GetDigestRoundTime();

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                entry.visitor_request_status = "cancelled";
                entry.modified_by   = name;
                entry.modified_date = now;

                // Cancelled → the visit won't happen; void arrival/safety/material and close the job
                // completely so it never lingers as an "open job" anywhere.
                VoidAndCloseJob(entry, name, now);

                await _s1context.SaveChangesAsync();

                if (notify)
                    await _digest.SendCancellationAsync(id);   // LINE (best-effort within the service)

                return (true, "Request cancelled.", notify);
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message, false);
            }
        }
    }
}
