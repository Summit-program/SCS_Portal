using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.TigerEHR;

namespace SCS_Portal.Filters
{
    // Admin only
    public class AdminOnlyAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;
            var employee_id = httpContext.Session.GetString(SessionKeys.EmployeeId);

            if (string.IsNullOrEmpty(employee_id))
            {
                context.Result = new RedirectToActionResult("Login", "Home", null);
                return;
            }

            var dbContext = httpContext.RequestServices.GetRequiredService<ApplicationDBContext>();
            var s1context = httpContext.RequestServices.GetRequiredService<S1DigitalizeDBContext>();

            // Query 1: Get employee from ApplicationDBContext (must be active)
            var employee = dbContext.PNT_Person
                .FirstOrDefault(x => x.PersonCode == employee_id && x.ResignStatus == true);

            if (employee == null)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            // Query 2: Check if admin in S1DigitalizeDBContext
            var isAdmin = s1context.MasAuthorize
                .Any(a => a.personID == employee.PersonID
                       && a.is_active == true
                       && (a.role == AppConstants.Roles.Admin || a.role == AppConstants.Roles.User));

            if (!isAdmin)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }

    // approver only
    public class ApproverOnlyAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;
            var employee_id = httpContext.Session.GetString(SessionKeys.EmployeeId);

            if (string.IsNullOrEmpty(employee_id))
            {
                context.Result = new RedirectToActionResult("Login", "Home", null);
                return;
            }

            var dbContext = httpContext.RequestServices.GetRequiredService<ApplicationDBContext>();

            // Query 1: Get employee from ApplicationDBContext (must be active)
            var employee = dbContext.PNT_Person
                .FirstOrDefault(x => x.PersonCode == employee_id && x.ResignStatus == true);

            if (employee == null)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            // Query 3: Check if approver in ApplicationDBContext
            var isApprover = dbContext.TAM_ApproveGroup
                .Any(g => g.personid1 == employee.PersonID);

            if (!isApprover)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }

    //  GA only
    public class GAOnlyAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;
            var employee_id = httpContext.Session.GetString(SessionKeys.EmployeeId);

            if (string.IsNullOrEmpty(employee_id))
            {
                context.Result = new RedirectToActionResult("Login", "Home", null);
                return;
            }

            var dbContext = httpContext.RequestServices.GetRequiredService<ApplicationDBContext>();

            // Query 1: Get employee with department from ApplicationDBContext
            var employee = dbContext.PNT_Person
                .Join(dbContext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new { emp, dept })
                .FirstOrDefault(x => x.emp.PersonCode == employee_id);

            if (employee == null)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            // Check if department is General Administration
            var isGA = employee.dept.deptName == AppConstants.Departments.GA;

            // Must be BOTH admin AND GA
            if (!isGA)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }

    // admin or approver only
    public class AdminOrApproverOnlyAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;
            var employee_id = httpContext.Session.GetString(SessionKeys.EmployeeId);

            if (string.IsNullOrEmpty(employee_id))
            {
                context.Result = new RedirectToActionResult("Login", "Home", null);
                return;
            }

            var dbContext = httpContext.RequestServices.GetRequiredService<ApplicationDBContext>();
            var s1context = httpContext.RequestServices.GetRequiredService<S1DigitalizeDBContext>();

            // Query 1: Get employee from ApplicationDBContext (must be active)
            var employee = dbContext.PNT_Person
                .FirstOrDefault(x => x.PersonCode == employee_id && x.ResignStatus == true);

            if (employee == null)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            // Query 3: Check if approver in ApplicationDBContext
            var isApprover = dbContext.TAM_ApproveGroup
                .Any(g => g.personid1 == employee.PersonID);

            // Query 2: Check if admin in S1DigitalizeDBContext (must have role == "Admin" or "User")
            var isAdmin = s1context.MasAuthorize
                .Any(a => a.personID == employee.PersonID
                       && a.is_active == true
                       && (a.role == AppConstants.Roles.Admin || a.role == AppConstants.Roles.User));

            if (!isApprover && !isAdmin)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }

    //  Scrap Admin or admin or (Supervisor, Manager, Leader)
    public class ScrapOnlyAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var httpContext = context.HttpContext;
            var employee_id = httpContext.Session.GetString(SessionKeys.EmployeeId);
            var dbContext = httpContext.RequestServices.GetRequiredService<ApplicationDBContext>();
            var s1context = httpContext.RequestServices.GetRequiredService<S1DigitalizeDBContext>();

            if (string.IsNullOrEmpty(employee_id))
            {
                context.Result = new RedirectToActionResult("Login", "Home", null);
                return;
            }

            var person = dbContext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == employee_id && p.ResignStatus == true);

            if (person == null)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            var isPositionAuthorized = dbContext.PNM_Position
                .Any(pos => pos.PositionID == person.PositionID
                    && (pos.PositionNameE == AppConstants.Positions.Leader
                        || pos.PositionNameE == AppConstants.Positions.Manager
                        || pos.PositionNameE == AppConstants.Positions.Supervisor));

            var isRoleAuthorized = s1context.MasAuthorize
                .Any(m => m.personID == person.PersonID
                    && m.is_active == true
                    && (m.role == AppConstants.Roles.TP_Admin
                        || m.role == AppConstants.Roles.FI_Admin
                        || m.role == AppConstants.Roles.FM_Admin
                        || m.role == AppConstants.Roles.Admin));


            if (!isPositionAuthorized && !isRoleAuthorized)
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            base.OnActionExecuting(context);
        }
    }

}