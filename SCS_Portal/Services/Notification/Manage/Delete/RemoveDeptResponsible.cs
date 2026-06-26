namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public async Task<(bool success, string message)> RemoveDeptResponsibleAsync(int id)
        {
            var entry = await _s1context.MasNotificationResponsibleDept.FindAsync(id);
            if (entry == null) return (false, "Record not found.");

            _s1context.MasNotificationResponsibleDept.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "Responsible department removed.");
        }
    }
}
