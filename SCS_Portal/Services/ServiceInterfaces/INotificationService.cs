namespace SCS_Portal.Services.ServiceInterfaces
{
    public class NotificationCounts
    {
        // System Admin
        public int AdminNoti { get; set; }
        public int CarAdminNoti { get; set; }            // carAdminNoti            — all pending + all not returned (admin, no team filter)
        
        // Meeting Rooms
        public int PendingBookingNoti { get; set; }      // pendingBookingNoti      — pending room bookings
        // Cars
        public int CarNoti { get; set; }                 // carNoti                 — pending + not returned + maintenance
        public int CountUserCarNotReturned { get; set; } // countUserCarNotReturned — user's own overdue cars
        public int CarMaintenance { get; set; }
        // Scrap
        public int ScrapPendingNoti { get; set; }        // scrapPendingNoti        — pending scrap checks
       
        
    }

    public interface INotificationService
    {
        NotificationCounts GetNotificationCounts(string? employeeId, HashSet<string> perms);
    }
}
