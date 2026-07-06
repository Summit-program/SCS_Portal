namespace SCS_Portal.Services.ServiceInterfaces
{
    // One email per responsible PERSON, aggregating every notification they own that has pending items.
    public class NotificationEmailDto
    {
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;   // "FnameE LnameE" — the greeting
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public List<string> Notifications { get; set; } = new();   // notification names, for logging
    }

    public interface INotificationService
    {
        // Per-user badge counts keyed by MasNotification.notification_code (== the ViewData key).
        Dictionary<string, int> GetNotificationCounts(string? employeeId, HashSet<string> perms);

        // System-wide email list: each notification that has active responsibles and a global
        // count > 0, with its recipients' emails resolved from PNT_PersonDetail.
        // baseUrl ("scheme://host" from the dispatch request) builds the email's portal link.
        List<NotificationEmailDto> BuildResponsibleEmails(string baseUrl);
    }
}
