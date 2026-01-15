using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SCS_Portal.Data;

namespace SCS_Portal.Filters
{
    public class AdminOnlyAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;
            var employee_id = httpContext.Session.GetString("employee_id");

            if (string.IsNullOrEmpty(employee_id))
            {
                context.Result = new RedirectToActionResult("Login", "Home", null);
                return;
            }

            // Get services from DI
            var dbContext = httpContext.RequestServices.GetService<ApplicationDBContext>();

            var employee = dbContext.PNT_Person
                .Join(dbContext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new { emp, dept })
                .FirstOrDefault(x => x.emp.PersonCode == employee_id);

            if (employee == null || employee.dept.deptName != "General Administration")
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }
}