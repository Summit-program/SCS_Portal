namespace SCS_Portal.Services.ServiceInterfaces
{
    public class NotificationCounts
    {
        public int PendingBookingNoti { get; set; }
        public int CarPendingBookingNoti { get; set; }
        public int CarNeedMaintenanceNoti { get; set; }
        public int CarNotReturnedNoti { get; set; }
        public int PendingCarAdmin { get; set; }
        public int CountUserCarNotReturned { get; set; }
        public int ScrapPendingNoti { get; set; }
    }

    public interface INotificationService
    {
        NotificationCounts GetNotificationCounts(string? employeeId, bool isAdmin, bool isApprover, bool isGA, bool isScrapChecker = false);
    }
}
