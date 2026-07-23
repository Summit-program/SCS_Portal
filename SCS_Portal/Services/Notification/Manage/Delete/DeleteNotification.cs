namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public async Task<(bool success, string message)> DeleteNotificationAsync(int id)
        {
            var entry = await _s1context.MasNotification.FindAsync(id);
            if (entry == null) return (false, "Notification not found.");

            // FK guard: responsibles reference notification_code
            if (_s1context.MasNotificationResponsible.Any(r => r.notification_code == entry.notification_code))
                return (false, "Remove this notification's responsible people first.");

            _s1context.MasNotification.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "Notification deleted.");
        }
    }
}
