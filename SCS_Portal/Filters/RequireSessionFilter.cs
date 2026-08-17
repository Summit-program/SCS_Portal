using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SCS_Portal.Constants;

namespace SCS_Portal.Filters
{
    /// <summary>
    /// Rejects a request whose session carries no logged-in employee, before the action runs.
    /// Put it on the controller; opt a page render out with <see cref="SkipRequireSessionAttribute"/>.
    /// </summary>
    /// <remarks>
    /// Every action that acts on behalf of a person had been opening with the same three lines —
    /// read the session, check it, return an error — and the error text had drifted into three
    /// different answers to the same situation. One filter gives one answer, and lets an action
    /// body be about the operation it performs.
    ///
    /// The answer is shaped for the caller: an <c>[ApiController]</c> gets a bare 401 because its
    /// callers branch on status, while an MVC action gets the <c>{ success, message }</c> body the
    /// page scripts already read.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class RequireSessionAttribute : Attribute, IFilterFactory
    {
        public bool IsReusable => true;

        public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) => new RequireSessionFilter();
    }

    /// <summary>
    /// Exempts one action from <see cref="RequireSessionAttribute"/>. For page renders, which
    /// redirect a signed-out browser to Login through <c>SetLoginNameInViewData()</c> instead —
    /// landing a browser on a JSON error would strand it.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class SkipRequireSessionAttribute : Attribute { }

    /// <summary>
    /// Makes <see cref="RequireSessionAttribute"/> answer this MVC action with a bare 401 instead
    /// of the JSON body. For actions whose success case is not JSON — a file download would
    /// otherwise hand the browser a JSON blob named like a spreadsheet.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class SessionExpiredAsUnauthorizedAttribute : Attribute { }

    public sealed class RequireSessionFilter : IActionFilter
    {
        public const string SessionExpiredMessage = "Session expired. Please log in again.";

        public void OnActionExecuting(ActionExecutingContext context)
        {
            var metadata = context.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<SkipRequireSessionAttribute>().Any()) return;

            var employeeId = context.HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (!string.IsNullOrWhiteSpace(employeeId)) return;

            var isApi = context.Controller.GetType()
                .GetCustomAttributes(typeof(ApiControllerAttribute), inherit: true).Length > 0;

            context.Result = isApi || metadata.OfType<SessionExpiredAsUnauthorizedAttribute>().Any()
                ? new UnauthorizedResult()
                : new JsonResult(new { success = false, message = SessionExpiredMessage });
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
