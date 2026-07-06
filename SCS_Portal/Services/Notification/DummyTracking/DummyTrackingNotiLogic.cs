namespace SCS_Portal.Services.Notification.DummyTracking
{
    // controller "DummyTracking".
    public class DummyTrackingNotiLogic : INotiLogic
    {
        // dummyPendingNoti — gated by Dummy.Summary (on the row).
        public int DummyPending(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnDummyTracking.Count(t => t.dummy_tracking_status == "pending");
    }
}
