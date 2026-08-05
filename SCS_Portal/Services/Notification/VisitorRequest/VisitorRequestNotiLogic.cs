namespace SCS_Portal.Services.Notification.VisitorRequest
{
    // controller "VisitorRequest".
    public class VisitorRequestNotiLogic : INotiLogic
    {
        // pendingVisitorRequest — gated by Visitor.approver (on the row). Awaiting approval.
        public int VisitorPending(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnVisitorRequest.Count(r => r.visitor_request_status == "pending");

        // pendingVisitorSecurity — approved visitors whose arrival is not yet recorded (all pending, any date).
        public int SecurityPending(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnVisitorRequest.Count(r => r.visitor_request_status == "approved"
                && (r.visitor_request_arrival_status == null || r.visitor_request_arrival_status == "pending"));

        // openVisitorRequest — approved jobs not yet closed (the Closure page Open tab).
        public int ClosureOpen(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnVisitorRequest.Count(r => r.visitor_request_status == "approved"
                && !r.visitor_request_job_status);

        // openVisitorSHE — approved requests whose safety part is not yet closed (the SHE page Open tab).
        public int SafetyPending(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnVisitorRequest.Count(r => r.visitor_request_status == "approved"
                && !r.visitor_request_safety_closed);

        // openMyVisitor — approved jobs still open where the logged-in user is the RESPONSIBLE person
        // (they own closing the job). Per-user: scoped by visitor_request_responsible_person, which
        // stores "Fname Lname" (same string the responsible-person picker and MyVisitor filter use).
        public int MyVisitorOpen(NotiContext ctx, IReadOnlyDictionary<string, int> computed)
        {
            if (string.IsNullOrEmpty(ctx.EmployeeId)) return 0;   // system/dispatch mode → no personal count
            var name = ctx.EmployeeLookup.GetEmployeeByCode(ctx.EmployeeId)?.Name;
            if (string.IsNullOrEmpty(name)) return 0;
            var today = DateOnly.FromDateTime(ctx.Now);
            return ctx.S1.TrnVisitorRequest.Count(r => r.visitor_request_status == "approved"
                && !r.visitor_request_job_status
                && r.visitor_request_responsible_person == name
                && r.visitor_request_visit_date <= today);   // don't nudge for visits that haven't happened yet
        }
    }
}
