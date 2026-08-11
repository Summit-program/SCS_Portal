namespace SCS_Portal.Services.Notification.PMCheckSheet
{
    // controller "PMCheckSheet".
    public class PMCheckSheetNotiLogic : INotiLogic
    {
        // pmCheckSheetPendingNoti — ungated on the row for now (the menu is open to everyone;
        // when the PMCheckSheet permission script lands, set permission_code on the row too,
        // mirroring how dummyPendingNoti is gated by Dummy.Summary).
        public int CheckSheetPending(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnCheckSheet.Count(t => t.check_sheet_status == "pending");
    }
}
