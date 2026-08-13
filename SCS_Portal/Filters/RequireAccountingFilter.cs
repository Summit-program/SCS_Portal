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
            // Every Budget Control controller derives from BaseController, which owns the
            // per-request permission set — a controller that does not simply is not gated here.
            if (context.Controller is not BaseController controller) return;
            if (controller.HasPermission(BudgetPermissionCodes.AFAuth)) return;

            var isApi = context.Controller.GetType()
                .GetCustomAttributes(typeof(ApiControllerAttribute), inherit: true).Length > 0;

            context.Result = isApi
                ? new ForbidResult()
                : new JsonResult(new { success = false, message = AccessDeniedMessage });
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
