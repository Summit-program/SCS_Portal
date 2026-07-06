using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.Notification.ScrapRecorder
{
    // controller "ScrapRecorder".
    public class ScrapRecorderNotiLogic : INotiLogic
    {
        // scrapPendingNoti — gated by Scrap.Check (on the row).
        public int ScrapPending(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnScrap.Count(s => s.scrap_status == scrap_status.pending);
    }
}
