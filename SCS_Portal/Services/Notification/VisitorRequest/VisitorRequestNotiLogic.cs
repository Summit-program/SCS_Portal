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
    }
}
