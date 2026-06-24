namespace SCS_Portal.Services.ServiceInterfaces
{
    public class NotificationCounts
    {
        // System Admin
        public int AdminNoti { get; set; }

        // Meeting Rooms
        public int PendingBookingNoti { get; set; }      // pendingBookingNoti      — pending room bookings

        // Cars
        public int CarNoti { get; set; }                 // carNoti         — module badge = carApprovalNoti + carAdminNoti
        public int CarApprovalNoti { get; set; }         // carApprovalNoti — team-filtered pending (Car.Approve)
        public int CarAdminNoti { get; set; }            // carAdminNoti    — all pending + overdue (SysAdmin.CarApproval)
        public int CountUserCarNotReturned { get; set; } // countUserCarNotReturned — user's own overdue cars
        public int CarMaintenance { get; set; }
        // Scrap
        public int ScrapPendingNoti { get; set; }        // scrapPendingNoti        — pending scrap checks

        // Dummy Tracking
        public int DummyPendingNoti { get; set; }        // dummyPendingNoti        — pending dummy tracking records

    }

    public interface INotificationService
    {
        NotificationCounts GetNotificationCounts(string? employeeId, HashSet<string> perms);
    }
}
