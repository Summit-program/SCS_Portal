namespace SCS_Portal.Services.Notification
{
    /// <summary>
    /// Marker for a domain's notification-count logic (option B — data-driven binding).
    /// The class name minus the "NotiLogic" suffix must equal MasNotification.notification_controller,
    /// and each public method named after a notification_action computes that notification's count:
    ///
    ///     public int &lt;Action&gt;(NotiContext ctx, IReadOnlyDictionary&lt;string, int&gt; computed)
    ///
    /// The dispatcher (NotificationService) resolves controller -&gt; class and action -&gt; method by
    /// reflection from the MasNotification row, so adding a notification = 1 DB row + 1 method here.
    /// 'computed' holds counts already produced this pass, so aggregates can sum them.
    /// </summary>
    public interface INotiLogic { }
}
