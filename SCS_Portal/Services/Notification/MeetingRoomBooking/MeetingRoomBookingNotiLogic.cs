using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.Notification.MeetingRoomBooking
{
    // controller "MeetingRoomBooking".
    public class MeetingRoomBookingNotiLogic : INotiLogic
    {
        // pendingBookingNoti — the any-of permission gate now lives on the MasNotification row
        // (permission_code = "Room.Approve\nRoom.Manage\nSysAdmin.CarApproval"); this is pure count.
        public int PendingBooking(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnBooking.Count(b =>
                b.booking_request_status == booking_request_status_type.pending
                && ctx.ActiveRoomIds.Contains(b.meeting_room_id));
    }
}
