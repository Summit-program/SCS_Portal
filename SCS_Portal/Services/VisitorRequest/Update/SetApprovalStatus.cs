using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        public async Task<(bool success, string message)> ApproveAsync(int id, string employeeCode)
            => await SetStatusAsync(id, "approved", null, employeeCode);

        public async Task<(bool success, string message)> RejectAsync(int id, string reason, string employeeCode)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return (false, "Reject reason is required.");
            return await SetStatusAsync(id, "rejected", reason.Trim(), employeeCode);
        }

        private async Task<(bool success, string message)> SetStatusAsync(int id, string status, string? rejectReason, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "pending")
                    return (false, $"This request is already {entry.visitor_request_status}.");

                var approverName = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                entry.visitor_request_status            = status;
                entry.visitor_request_approved_by       = approverName;
                entry.visitor_request_approved_datetime = now;
                entry.visitor_request_reject_reason     = rejectReason;
                entry.modified_by   = approverName;
                entry.modified_date = now;

                // §6.6 — classify timing at approval; it drives whether/how LINE is notified.
                string? timing = null;
                if (status == "approved")
                {
                    timing = _digest.ClassifyTiming(entry.visitor_request_visit_date, entry.visitor_request_time_in, now);
                    entry.visitor_request_timing_type = timing;
                }

                // Rejected requests never become a job — mark closed so they don't linger as an "open job".
                if (status == "rejected")
                    entry.visitor_request_job_status = true;

                await _s1context.SaveChangesAsync();

                if (status == "rejected") return (true, "Request rejected.");

                // BR-T1: same-day urgent (approved after the 07:50 round) -> supplementary LINE now.
                // BR-T2: retroactive -> never notified (kept for the record / stats only).
                if (timing == "urgent_same_day")
                {
                    var supp = await _digest.SendSupplementaryAsync(id);
                    return (true, supp.groups.Any(g => g.Sent)
                        ? "Request approved — same-day urgent; supplementary LINE notice sent."
                        : "Request approved — same-day urgent; LINE notice not sent (check configuration).");
                }
                if (timing == "retroactive")
                    return (true, "Request approved (retroactive — no LINE notification will be sent).");

                return (true, "Request approved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
