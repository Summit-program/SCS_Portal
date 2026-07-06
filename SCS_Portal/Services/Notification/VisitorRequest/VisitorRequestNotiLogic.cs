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

        // openMyVisitor — the requester's OWN approved jobs still open (needs closure). Per-user:
        // scoped by created_by, which stores "Fname Lname" (same string MyVisitor filters on).
        public int MyVisitorOpen(NotiContext ctx, IReadOnlyDictionary<string, int> computed)
        {
            if (string.IsNullOrEmpty(ctx.EmployeeId)) return 0;   // system/dispatch mode → no personal count
            var name = ctx.EmployeeLookup.GetEmployeeByCode(ctx.EmployeeId)?.Name;
            if (string.IsNullOrEmpty(name)) return 0;
            return ctx.S1.TrnVisitorRequest.Count(r => r.visitor_request_status == "approved"
                && !r.visitor_request_job_status
                && r.created_by == name);
        }
    }
}
