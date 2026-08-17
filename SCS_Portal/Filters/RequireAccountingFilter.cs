using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SCS_Portal.Controllers;
using SCS_Portal.Services.BudgetControl;

namespace SCS_Portal.Filters
{
    /// <summary>
    /// Refuses an action to anyone without Budget Control's Accounting authority
    /// (<c>BudgetControl.AFAuth</c>): freeze/unfreeze, Odoo sync, GL and category maintenance,
    /// and corrections on a frozen period.
    /// </summary>
    /// <remarks>
    /// The check itself is one line — the reason it earns a filter is that it had been pasted into
    /// twenty action bodies, where it reads as part of the operation rather than as the gate in
    /// front of it. The permission is still resolved per request by
    /// <c>BaseController.HasPermission</c>; this only moves where the answer is enforced.
    ///
    /// Data scope is a separate question and stays in the service layer: which department's rows
    /// a person may see is decided there, not here.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class RequireAccountingAttribute : Attribute, IFilterFactory
    {
        public bool IsReusable => true;

        public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) => new RequireAccountingFilter();
    }

    public sealed class RequireAccountingFilter : IActionFilter
    {
        public const string AccessDeniedMessage = "Access denied. Accounting only.";

        public void OnActionExecuting(ActionExecutingContext context)
        {
            // The permission set lives on BaseController. A controller that does not derive from
            // it cannot answer the question, so it is refused rather than waved through — an
            // ungated action behind an attribute that reads as a gate is the worse of the two.
            if (context.Controller is not BaseController controller)
            {
                context.Result = Denied(context);
                return;
            }

            if (controller.HasPermission(BudgetPermissionCodes.AFAuth)) return;

            context.Result = Denied(context);
        }

        // API callers get a real 403 with the message in the body. ForbidResult cannot be used
        // here: it writes no status of its own, it hands off to the cookie authentication
        // handler, and that redirects (302) to AccessDeniedPath — which this app never
        // configures and has no action for, so a fetch followed it all the way to a 404 and
        // never saw either the status or the reason.
        private static IActionResult Denied(ActionExecutingContext context)
        {
            var body = new { success = false, message = AccessDeniedMessage };

            var isApi = context.Controller.GetType()
                .GetCustomAttributes(typeof(ApiControllerAttribute), inherit: true).Length > 0;

            return isApi
                ? new ObjectResult(body) { StatusCode = StatusCodes.Status403Forbidden }
                : new JsonResult(body);
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
