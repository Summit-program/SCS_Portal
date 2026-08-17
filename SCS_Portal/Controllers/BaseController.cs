using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Helpers;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.Shared;
using SCS_Portal.Services.ServiceInterfaces;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Security.Claims;
using System.Text;

namespace SCS_Portal.Controllers
{
    public class BaseController : Controller
    {
        protected readonly ApplicationDBContext _tigercontext;
        protected readonly IConfiguration _config;
        protected readonly S1DigitalizeDBContext _s1context;

        // Lazy-resolved notification service
        private INotificationService? _notificationService;
        protected INotificationService NotificationService => _notificationService ??=
            HttpContext.RequestServices.GetRequiredService<INotificationService>();

        private HashSet<string>? _allowedPerms;
        private HashSet<string>? _deniedPerms;
        private bool _permsLoaded;

        protected HashSet<string> AllowedPerms { get { EnsurePermsLoaded(); return _allowedPerms!; } }
        protected HashSet<string> DeniedPerms  { get { EnsurePermsLoaded(); return _deniedPerms!;  } }
        /// <summary>
        /// The signed-in employee's person code, or empty when nobody is signed in.
        /// </summary>
        /// <remarks>
        /// An action guarded by <c>[RequireSession]</c> never sees the empty case — the filter has
        /// already answered the request by then — so a body can use this directly instead of
        /// re-reading and re-checking the session itself.
        /// </remarks>
        protected string EmployeeId =>
            HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? string.Empty;

        // protected internal, not protected: the action filters in Filters/ enforce permissions
        // before an action runs and need the same answer the action body would have got.
        protected internal bool HasPermission(string? code) => code == null || (AllowedPerms.Contains(code) && !DeniedPerms.Contains(code));
        protected bool IsMenuItemBlocked(int id)   => DeniedPerms.Contains($"item:{id}");

        private void EnsurePermsLoaded()
        {
            if (_permsLoaded) return;
            _permsLoaded = true;

            var personCode = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(personCode)) { _allowedPerms = new(); _deniedPerms = new(); return; }

            // Hit 1 (Tiger): user + all derived-role flags in one SQL with EXISTS subqueries
            var userInfo = _tigercontext.PNT_Person
                .Where(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true)
                .Select(p => new
                {
                    p.PersonID,
                    p.deptID,
                    IsGA = _tigercontext.PNM_Dept.Any(
                        d => d.deptID == p.deptID && d.deptName == AppConstants.Departments.GA),
                    IsApprover = _tigercontext.TAM_ApproveGroup.Any(
                        g => g.personid1 == p.PersonID),
                    IsScrapChecker = _tigercontext.PNM_Position.Any(
                        pos => pos.PositionID == p.PositionID
                            && (pos.PositionNameE == AppConstants.Positions.Leader
                             || pos.PositionNameE == AppConstants.Positions.Manager
                             || pos.PositionNameE == AppConstants.Positions.Supervisor)),
                    IsDummyChecker = _tigercontext.PNM_Position.Any(
                        pos => pos.PositionID == p.PositionID
                            && (pos.PositionNameE == AppConstants.Positions.Leader
                             || pos.PositionNameE == AppConstants.Positions.Manager
                             || pos.PositionNameE == AppConstants.Positions.Supervisor)),
                    IsPMCheckSheetChecker = _tigercontext.PNM_Position.Any(
                        pos => pos.PositionID == p.PositionID
                            && (pos.PositionNameE == AppConstants.Positions.Leader
                             || pos.PositionNameE == AppConstants.Positions.Manager
                             || pos.PositionNameE == AppConstants.Positions.Supervisor))
                })
                .FirstOrDefault();

            if (userInfo == null) { _allowedPerms = new(); _deniedPerms = new(); return; }

            // Hit 2 (S1): explicit role assignment
            var explicitRoleId = _s1context.MasAuthorize
                .Where(a => a.personID == userInfo.PersonID && a.is_active == true)
                .Select(a => a.role_id)
                .FirstOrDefault();

            var roleIds = new List<int>();
            if (explicitRoleId != null) roleIds.Add(explicitRoleId.Value);
            if (userInfo.IsGA)           roleIds.Add(AppConstants.RoleIds.GA);
            if (userInfo.IsApprover)     roleIds.Add(AppConstants.RoleIds.Approver);
            if (userInfo.IsScrapChecker) roleIds.Add(AppConstants.RoleIds.ScrapChecker);

            // DummyChecker resolves by role_name so a differing seeded role_id can't silently break it
            if (userInfo.IsDummyChecker)
            {
                var dummyCheckerRoleId = _s1context.MasRole
                    .Where(r => r.role_name == AppConstants.RoleNames.DummyChecker && r.role_isactive)
                    .Select(r => r.role_id)
                    .FirstOrDefault();
                if (dummyCheckerRoleId != 0) roleIds.Add(dummyCheckerRoleId);
            }

            // PMCheckSheetChecker resolves by role_name for the same reason
            if (userInfo.IsPMCheckSheetChecker)
            {
                var pmCheckSheetRoleId = _s1context.MasRole
                    .Where(r => r.role_name == AppConstants.RoleNames.PMCheckSheetChecker && r.role_isactive)
                    .Select(r => r.role_id)
                    .FirstOrDefault();
                if (pmCheckSheetRoleId != 0) roleIds.Add(pmCheckSheetRoleId);
            }

            // Hit 3 (S1): role permission codes (grants only) for all applicable roles
            var rolePerms = roleIds.Count > 0
                ? _s1context.MasRolePermission
                    .Where(rp => roleIds.Contains(rp.role_id) && rp.is_allowed)
                    .Select(rp => rp.permission_code)
                    .ToHashSet()
                : new HashSet<string>();

            // Hit 4 (S1): department-level grants/denies — lowest precedence layer
            var deptIdStr = ((long)userInfo.deptID).ToString();
            var deptPerms = _s1context.MasDepartmentPermission
                .Where(dp => dp.dept_id == deptIdStr)
                .Select(dp => new { dp.permission_code, dp.is_allow })
                .ToList();

            // Hit 5 (S1): person overrides — grants, denies, and "item:X" menu blocks (highest precedence)
            var personOverrides = _s1context.MasPersonPermission
                .Where(pp => pp.personID == userInfo.PersonID)
                .Select(pp => new { pp.permission_code, pp.is_allowed })
                .ToList();

            // Strict per-code precedence: dept (lowest) -> role -> person (highest).
            // The most specific layer that has an opinion on a code wins — allow or deny.
            var resolved = new Dictionary<string, bool>();
            foreach (var d in deptPerms)       resolved[d.permission_code] = d.is_allow;    // layer 1: dept
            foreach (var code in rolePerms)    resolved[code] = true;                        // layer 2: role (grant-only)
            foreach (var o in personOverrides) resolved[o.permission_code] = o.is_allowed;   // layer 3: person

            _allowedPerms = resolved.Where(kv => kv.Value).Select(kv => kv.Key).ToHashSet();
            _deniedPerms  = resolved.Where(kv => !kv.Value).Select(kv => kv.Key).ToHashSet();
        }

        public BaseController(IConfiguration config, ApplicationDBContext contextemp, S1DigitalizeDBContext s1context)
        {
            _tigercontext = contextemp;
            _config = config;
            _s1context = s1context;
        }

        protected bool SetLoginNameInViewData()
        {
            var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);

            // If session is empty, restore identity from the signed auth cookie (never a plaintext cookie)
            if (string.IsNullOrEmpty(employee_id) && User.Identity?.IsAuthenticated == true)
            {
                employee_id = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrEmpty(employee_id))
                    HttpContext.Session.SetString(SessionKeys.EmployeeId, employee_id);
            }

            var employee = _tigercontext.PNT_Person
                .Where(emp => emp.ResignStatus == true && emp.ChkDeletePerson == true)  // Only active employees
                .Join(_tigercontext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new
                    {
                        Employee = emp,
                        Department = dept
                    })
                .FirstOrDefault(u => u.Employee.PersonCode == employee_id);

            if (employee != null)
            {
                ViewData["name_en"] = employee.Employee.FnameE + " " + employee.Employee.LnameE;
                ViewData["employee_id"] = employee.Employee.PersonCode;
                ViewData["dept"] = DeptCodeHelper.Strip(employee.Department.deptCode);   // Cmb2Code, digits stripped -> "IT"
                ViewData["deptCode"] = employee.Department.deptCode;                     // full Cmb2Code, read by Views/BudgetControl/Expenses.cshtml
                ViewData["position"] = employee.Employee.PositionID;
                ViewData["group"] = employee.Employee.GroupCode;

                if (employee.Employee.PersonPic != null && employee.Employee.PersonPic.Length > 0)
                {
                    string base64String = Convert.ToBase64String(employee.Employee.PersonPic);
                    ViewData["profile_pic"] = $"data:image/jpeg;base64,{base64String}";
                }

                ViewBag.employee_id = employee.Employee.PersonCode;

                SetNotification();
                BuildSidebar();
                return false;
            }
            else
            {
                return true;
            }
        }


        protected async Task<string> GetEmployeeNameAsync(string employee_id)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employee_id)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            return person != null ? $"{person.FnameE} {person.LnameE}".Trim() : employee_id;
        }

        protected void SetNotification()
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            var counts = NotificationService.GetNotificationCounts(employeeId, AllowedPerms);

            // Keyed by MasNotification.notification_code; BuildSidebar reads these via ViewData[key].
            foreach (var kv in counts)
                ViewData[kv.Key] = kv.Value;
        }

        private void BuildSidebar()
        {
            // ViewBag values are the same dictionary as ViewData — read notification counts set above
            int GetNoti(string? key) => key != null && ViewData[key] is int v ? v : 0;

            var allModules = _s1context.MasMenuModule
                .Where(m => m.menu_module_isactive)
                .OrderBy(m => m.menu_module_sort_order)
                .Include(m => m.MenuItems)
                .AsEnumerable()
                .ToList();

            // A module's permitted, visible items → a leaf VM (badge = sum of item counts).
            SidebarModuleVM BuildLeaf(MasMenuModuleModel m)
            {
                var items = m.MenuItems
                    .Where(i => HasPermission(i.menu_item_permission_code) && !IsMenuItemBlocked(i.menu_item_id))
                    .OrderBy(i => i.menu_item_sort_order)
                    .Select(i => new SidebarItemVM
                    {
                        Label      = i.menu_item_label,
                        Controller = i.menu_item_controller,
                        Action     = i.menu_item_view,
                        Icon       = i.menu_item_icon,
                        NotiCount  = GetNoti(i.menu_item_notification)
                    }).ToList();
                return new SidebarModuleVM
                {
                    Label     = m.menu_module_label,
                    Icon      = m.menu_module_icon,
                    Items     = items,
                    NotiCount = items.Sum(i => i.NotiCount)
                };
            }

            // Big modules (no parent) carry their direct items (2-level compatibility) AND any small
            // modules nested under them. Badge auto-sums direct items + sub-modules; the assigned
            // menu_module_notification stays a fallback used only when that sum is 0 (legacy aggregates).
            var modules = allModules
                .Where(m => m.menu_parent_module_id == null)
                .Select(big =>
                {
                    var bigVm = BuildLeaf(big);
                    bigVm.SubModules = allModules
                        .Where(s => s.menu_parent_module_id == big.menu_module_id)
                        .Select(BuildLeaf)
                        .Where(s => s.Items.Any())
                        .ToList();

                    var sum = bigVm.Items.Sum(i => i.NotiCount) + bigVm.SubModules.Sum(s => s.NotiCount);
                    bigVm.NotiCount = (sum > 0 || string.IsNullOrEmpty(big.menu_module_notification))
                        ? sum
                        : GetNoti(big.menu_module_notification);
                    return bigVm;
                })
                .Where(m => m.Items.Any() || m.SubModules.Any())
                .ToList();

            ViewData["SidebarMenu"] = modules;
        }

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            base.OnActionExecuting(context);

            var ctrl   = context.RouteData.Values["controller"]?.ToString();
            var action = context.RouteData.Values["action"]?.ToString();

            // Home controller manages its own auth (Login/Logout/etc.)
            if (ctrl == "Home") return;

            // Public by direct link: hidden from the menu (still permission-gated in the sidebar),
            // but anyone holding the URL may open it — no login/permission check here.
            if (ctrl == "VisitorRequest" && action == "ManageVisitorSecurity") return;

            var item = _s1context.MasMenuItem.AsNoTracking().FirstOrDefault(
                i => i.menu_item_controller == ctrl && i.menu_item_view == action);

            // Check menu-item-level block first (covers public items too)
            if (item != null && IsMenuItemBlocked(item.menu_item_id))
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
                return;
            }

            // Not in menu or no permission required = public
            if (item?.menu_item_permission_code == null) return;

            if (!HasPermission(item.menu_item_permission_code))
                context.Result = new RedirectToActionResult("Index", "Home", null);
        }

        // Shared by the n8n API endpoint and the in-app test button: one email per responsible
        // person, greeting them by name, aggregating all their pending notifications.
        protected (int recipients, int sent, List<string> failed) DispatchResponsibleEmails()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var emails = NotificationService.BuildResponsibleEmails(baseUrl);
            int sent = 0;
            var failed = new List<string>();

            foreach (var e in emails)
            {
                try
                {
                    SendEmail(e.Name, e.Email, "", e.Subject, e.Body, "S1-Digitalize");
                    sent++;
                }
                catch
                {
                    failed.Add(e.Email);
                }
            }

            return (emails.Count, sent, failed);
        }

        // Personal digest: one email per employee with their own pending items (car not returned,
        // visitor jobs to close, …). Recipients are the item owners, not MasNotificationResponsible.
        protected (int recipients, int sent, List<string> failed) DispatchPersonalEmails()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var emails = NotificationService.BuildPersonalEmails(baseUrl);
            int sent = 0;
            var failed = new List<string>();

            foreach (var e in emails)
            {
                try
                {
                    SendEmail(e.Name, e.Email, "", e.Subject, e.Body, "S1-Digitalize");
                    sent++;
                }
                catch
                {
                    failed.Add(e.Email);
                }
            }

            return (emails.Count, sent, failed);
        }

        protected void SendEmail(string dear, string email, string cc, string subject, string content, string systemName)
        {
            // Get email settings from appsettings.json
            var smtpHost = _config["EmailSettings:SmtpHost"]!;
            var smtpPort = int.Parse(_config["EmailSettings:SmtpPort"]!);
            var smtpUsername = _config["EmailSettings:SmtpUsername"];
            var smtpPassword = _config["EmailSettings:SmtpPassword"];
            var fromEmail = _config["EmailSettings:FromEmail"]!;

            MailMessage message = new MailMessage();
            message.From = new MailAddress(fromEmail);
            message.To.Add(email);

            // ตรวจสอบว่ามีที่อยู่ CC หรือไม่
            if (!string.IsNullOrEmpty(cc))
            {
                // แยกที่อยู่ CC ด้วยเครื่องหมายจุลภาค
                string[] ccAddresses = cc.Split(',');

                // สร้างที่อยู่ CC สำหรับแต่ละที่อยู่
                foreach (var ccAddress in ccAddresses)
                {
                    message.CC.Add(ccAddress.Trim());
                }
            }

            message.Subject = subject + " | " +systemName;
            message.Body = BuildEmailHtml(dear, content);
            message.IsBodyHtml = true;

            SmtpClient smtp = new SmtpClient();
            smtp.Host = smtpHost;
            smtp.Port = smtpPort;
            smtp.EnableSsl = true;
            smtp.UseDefaultCredentials = false;
            smtp.Credentials = new NetworkCredential(smtpUsername, smtpPassword);
            smtp.Send(message);
        }

        // Branded email shell used by SendEmail (and by preview endpoints so they render identically).
        //   {0} = dear (recipient greeting)   {1} = content (HTML body)
        protected string BuildEmailHtml(string dear, string content)
        {
            return string.Format(@"<!DOCTYPE html>
        <html>
        <head>
        <style>
        body {{
            background-color: #F8F9F9;
            font-family: Calibri, Arial, Helvetica, sans-serif;
            font-size: 14px;
            line-height: 1.4;
            padding: 0;
            padding-top: 15px;
        }}
        </style>
        </head>
        <body>
            <table align=""center"" bgcolor=""white"" width=""95%"" border=""0"" cellspacing=""0"" cellpadding=""0"" style=""max-width:650px;margin:0 auto;border-width:1px 1px 0 1px;border-style:solid;border-color:#D4D9DD;"">
                <tbody>
                    <tr>
                        <td bgcolor=""white"" style=""padding:1.5em 2em;border-bottom:1px solid #DDE3E7;border-top: 5px solid #0074a5;"">
                            <table bgcolor=""white"" width=""100%"" border=""0"" cellspacing=""0"" cellpadding=""0"">
                                <tbody>
                                    <tr>
                                        <td valign=""top"">
                                            <table border=""0"" cellspacing=""0"" cellpadding=""0"" width=""100%"">
                                                <tbody>
                                                    <tr>
                                                        <td>
                                                            <table>
                                                                <tbody>
                                                                    <tr>
                                                                        <td width=""100%"">
                                                                            <h4 style=""color:#222222; font-size:20px; margin:0; line-height:25px"">Dear {0} </h4>
                                                                        </td>
                                                                        <td bgcolor=""#CDCDCD"" height=""10"" style=""color:white; font-size:12px; border-radius:2px; margin-top:3px; line-height:12px"">
                                                                            S1
                                                                        </td>
                                                                    </tr>
                                                                </tbody>
                                                            </table>
                                                        </td>
                                                    </tr>
                                                    <tr>
                                                        <td>
                                                            <br>
                                                            <p>
                                                                {1}
                                                            </p>
                                                        </td>
                                                    </tr>
                                                    <tr>
                                                        <td style=""font-size:12px;color:#848484;text-align: right;"">
                                                            <br>
                                                            <hr>
                                                            S1 - Digitalize
                                                        </td>
                                                    </tr>
                                                </tbody>
                                            </table>
                                        </td>
                                    </tr>
                                </tbody>
                            </table>
                        </td>
                    </tr>
                </tbody>
            </table>
        </body>
        </html>", dear, content);
        }

        //protected void SentMailLink(string dear, string email, string cc, string subject, string contant, string link, string textlink, string filename)
        //{
        //    MailMessage message = new MailMessage();
        //    message.From = new MailAddress("helpdos@dexon-technology.com");
        //    message.To.Add(email);

        //    // ตรวจสอบว่ามีที่อยู่ CC หรือไม่
        //    if (!string.IsNullOrEmpty(cc))
        //    {
        //        // แยกที่อยู่ CC ด้วยเครื่องหมายจุลภาค
        //        string[] ccAddresses = cc.Split(',');

        //        // สร้างที่อยู่ CC สำหรับแต่ละที่อยู่
        //        foreach (var ccAddress in ccAddresses)
        //        {
        //            message.CC.Add(ccAddress.Trim());
        //        }
        //    }

        //    message.Subject = subject + " | HR Management Systems";
        //    string htmlBody = string.Format(@"<!DOCTYPE html>
        //        <html>
        //        <head>
        //        <style>
        //        body {{
        //            background-color: #F8F9F9;
        //            font-family: Calibri, Arial, Helvetica, sans-serif;
        //            font-size: 14px;
        //            line-height: 1.4;
        //            padding: 0;
        //            padding-top: 15px;
        //        }}
        //        </style>
        //        </head>
        //        <body>
        //            <table align=""center"" bgcolor=""white"" width=""95%"" border=""0"" cellspacing=""0"" cellpadding=""0"" style=""max-width:650px;margin:0 auto;border-width:1px 1px 0 1px;border-style:solid;border-color:#D4D9DD;"">
        //                <tbody>
        //                    <tr>
        //                        <td bgcolor=""white"" style=""padding:1.5em 2em;border-bottom:1px solid #DDE3E7;border-top: 5px solid #0074a5;"">
        //                            <table bgcolor=""white"" width=""100%"" border=""0"" cellspacing=""0"" cellpadding=""0"">
        //                                <tbody>
        //                                    <tr>
        //                                        <td valign=""top"">
        //                                            <table border=""0"" cellspacing=""0"" cellpadding=""0"" width=""100%"">
        //                                                <tbody>
        //                                                    <tr>
        //                                                        <td>
        //                                                            <table>
        //                                                                <tbody>
        //                                                                    <tr>
        //                                                                        <td width=""100%"">
        //                                                                            <h4 style=""color:#222222; font-size:20px; margin:0; line-height:25px"">Dear {0} </h4>
        //                                                                        </td>
        //                                                                        <td bgcolor=""#CDCDCD"" height=""10"" style=""color:white; font-size:12px; border-radius:2px; margin-top:3px; line-height:12px"">
        //                                                                            DOS
        //                                                                        </td>
        //                                                                    </tr>
        //                                                                </tbody>
        //                                                            </table>
        //                                                        </td>
        //                                                    </tr>
        //                                                    <tr>
        //                                                        <td>
        //                                                            <br>
        //                                                            <p>
        //                                                                {1}
        //                                                            </p>
        //                                                        </td>
        //                                                    </tr>
        //                                                    <tr>
        //                                                        <table cellspacing=""0"" cellpadding=""6"">
        //                                                            <tbody>
        //                                                                <tr>
        //                                                                    <td bgcolor=""#0074a5"" style=""color:white;border-radius:5px;padding:8px 20px;"">
        //                                                                    <p style=""color:white;font-size:12px;display:inline;margin:0;padding:0 5px;line-height:18px;"">
        //                                                                        <a href=""{2}"" style=""color:#FFF;text-decoration:none;"">{3}
        //                                                                    </p>
        //                                                                    </td>
        //                                                                </tr>
        //                                                            </tbody>
        //                                                        </table>
        //                                                    </tr>
        //                                                    <tr>
        //                                                        <td style=""font-size:12px;color:#848484;text-align: right;"">
        //                                                            <br>
        //                                                            <hr>
        //                                                            DEXON OMNIA SYSTEM
        //                                                        </td>
        //                                                    </tr>
        //                                                </tbody>
        //                                            </table>
        //                                        </td>
        //                                    </tr>
        //                                </tbody>
        //                            </table>
        //                        </td>
        //                    </tr>
        //                </tbody>
        //            </table>
        //        </body>
        //        </html>", dear, contant, link, textlink);
        //    message.Body = htmlBody;
        //    message.IsBodyHtml = true;

        //    // แนบไฟล์ PDF
        //    if (filename != "")
        //    {
        //        string pdfFilePath = @"C:\File\CrystalReport\" + filename + ".pdf";
        //        Attachment pdfAttachment = new Attachment(pdfFilePath, MediaTypeNames.Application.Pdf);
        //        message.Attachments.Add(pdfAttachment);
        //    }

        //    SmtpClient smtp = new SmtpClient();
        //    smtp.Host = "email-smtp.ap-southeast-1.amazonaws.com";
        //    smtp.Port = 587;
        //    smtp.EnableSsl = true;
        //    smtp.UseDefaultCredentials = false;
        //    smtp.Credentials = new NetworkCredential("AKIAXJYY7PZO6IUW26MR", "BFwc7/81bMFVebjGLu4FEu9bv27wf9NS6CnVpdF0BPrn");
        //    smtp.Send(message);
        //}

        //protected void SendLeaveRequestEmail(Leave_DetailModel leave, MasEmployeeModel employee, string departmentName, string emailHOD, string hodName)
        //{
        //    string subject = $"Leave Request from : {employee.firstname_en} {employee.lastname_en}";

        //    string startDate = leave.leave_start_date.ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture);
        //    string endDate = leave.leave_end_date.ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture);
        //    string nowDate = DateTime.Now.ToString("MMMM dd, yyyy hh:mm:ss tt", CultureInfo.InvariantCulture);

        //    string content = $@"
        //                        Please proceed a leave approval with a detail below :<br><br>
        //                        Request date : {nowDate}<br><br>
        //                        Name : {employee.firstname_en} {employee.lastname_en}<br>
        //                        Department : {departmentName}<br><br>

        //                        Leave Type : {leave.LeaveRemain.MasLeave.masleave_description_en}<br>
        //                        Start Leave : {startDate}<br>
        //                        End Leave : {endDate}<br>
        //                        No. of Days : {leave.leave_total} Days<br>
        //                        Duration time : {leave.leave_start_time} To {leave.leave_end_time}<br>
        //                        Leave Reason : {leave.leave_reason}<br><br>

        //                        You can Approve or Deny request from the link below :
        //                    ";

        //    string link = $"https://omnia.dexon-technology.com/DOS_HRMS/Leave/ListLeave"; //$"https://yourdomain.com/Leave/ApproveByHOD?leaveId={leave.leave_id}";
        //    string linkText = "HOD : Approve Leave Request";

        //    // เรียกใช้งานฟังก์ชันส่งเมลพร้อมลิงก์
        //    SentMailLink(
        //        dear: hodName,
        //        email: emailHOD,
        //        cc: "",
        //        subject: subject,
        //        contant: content,
        //        link: link,
        //        textlink: linkText,
        //        filename: ""
        //    );
        //}

        //protected void SendLeaveResultEmail(
        //    Leave_DetailModel leave,
        //    MasEmployeeModel employee,
        //    string deptName,
        //    string approvedBy,
        //    string approverRole,
        //    string statusResult)
        //{
        //    string subject = $"{approverRole} : Result of Leave Request : {employee.firstname_en} {employee.lastname_en}";
        //    string requestDate = leave.created_date.ToString("M/d/yyyy hh:mm:ss tt", CultureInfo.InvariantCulture);
        //    string effectiveDate = leave.leave_start_date.ToString("M/d/yyyy", CultureInfo.InvariantCulture);
        //    string dueDate = leave.leave_end_date.ToString("M/d/yyyy", CultureInfo.InvariantCulture);
        //    string nowDate = DateTime.Now.ToString("M/d/yyyy hh:mm:ss tt", CultureInfo.InvariantCulture);

        //    string content = $@"
        //        Request TimeStamp : {requestDate}<br>
        //        Name : {employee.firstname_en} {employee.lastname_en}<br>
        //        Department : {deptName}<br><br>

        //        Type : {leave.LeaveRemain.MasLeave.masleave_description_en}<br>
        //        Effective Date : {effectiveDate}<br>
        //        Due Date : {dueDate}<br>
        //        No. of Days : {leave.leave_total}<br><br>

        //        Leave Reason : {leave.leave_reason}<br>
        //        Result : {approverRole} {statusResult} by {approvedBy}<br>
        //        TimeStamp : {nowDate}<br><br>

        //        DOS Leave System
        //    ";

        //    // ส่งเมล์กลับไปยังพนักงานผู้ขอลา
        //    SentMail(
        //        dear: $"{employee.firstname_en} {employee.lastname_en}",
        //        email: employee.email,
        //        cc: "",
        //        subject: subject,
        //        contant: content
        //    );
        //}

        protected void writeEventLog(String Message)
        {
            try
            {
                var username = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                var ipAddress = HttpContext.Connection.RemoteIpAddress;
                var forwardedIpAddress = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
                var clientIpAddress = !string.IsNullOrEmpty(forwardedIpAddress) ? forwardedIpAddress : ipAddress!.ToString();

                string logMessage = $"{DateTime.Now:dd-MM-yyyy HH:mm:ss} : {username}[{clientIpAddress}] :: {Message}";

                // Just output to debug console instead of file
                System.Diagnostics.Debug.WriteLine(logMessage);
                Console.WriteLine(logMessage);
            }
            catch (Exception ex)
            {
                // Silently fail
                System.Diagnostics.Debug.WriteLine($"Logging failed: {ex.Message}");
            }
        }
        //protected void ServiceExportPDF(string filename, string datetime, string parameter1, string parameter2, string parameter3, string parameter4, string parameter5, string parameter6, string parameter7, string dbname)
        //{
        //    // ระบุ path ที่ตั้งอยู่ของ service.exe
        //    string servicePath = @"C:\ServiceExportPDF\ServiceExportPDF.exe";
        //    //string servicePath = @"D:\ServiceExportPDF\ServiceExportPDF\bin\Release\ServiceExportPDF.exe";

        //    string arguments = $"{filename} {datetime} {parameter1} {parameter2} {parameter3} {parameter4} {parameter5} {parameter6} {parameter7} {dbname}";

        //    ProcessStartInfo psi = new ProcessStartInfo
        //    {
        //        FileName = servicePath,
        //        Arguments = arguments,
        //        CreateNoWindow = true, // ไม่แสดงหน้าต่างของ process
        //        UseShellExecute = false,
        //        RedirectStandardOutput = true,
        //        RedirectStandardError = true
        //    };

        //    using (Process process = new Process { StartInfo = psi })
        //    {
        //        // เริ่มต้น service
        //        process.Start();

        //        // รอให้ .exe ทำงานเสร็จ
        //        process.WaitForExit();

        //        // ตัวอย่าง: รอให้ process ทำงานเสร็จและดึง output
        //        string output = process.StandardOutput.ReadToEnd();
        //        string error = process.StandardError.ReadToEnd();
        //    }
        //}


        //****************************************
        //******* Export Excel *******************
        //****************************************

        //หาข้อมูลเข้า Excel
        //private DataTable GetDataFromDatabase(string excel, string Key)
        //{
        //    DataTable dataTable = new DataTable();

        //    if (excel == "Certificate")
        //    {
        //        var Query = (from c in _contextemp.TrnCertificate
        //                     join mc in _contextemp.MasCertificate
        //                     on c.certificate_id equals mc.certificate_id into certGroup
        //                     from mc in certGroup.DefaultIfEmpty()
        //                     where c.SessionKeys.EmployeeId == Key && c.trncertificate_history == 0
        //                     select new ExportCert
        //                     {
        //                         SessionKeys.EmployeeId = c.SessionKeys.EmployeeId,
        //                         Certificate_no = c.trncertificate_num,
        //                         Certificate_name = c.trncertificate_name == "" ? mc.certificate_name : c.trncertificate_name,
        //                         Certificate_group = c.trncertificate_group == "" ? mc.certificate_groups : c.trncertificate_group,
        //                         Certificate_type = c.trncertificate_type == "" ? mc.certificate_type : c.trncertificate_type,
        //                         trncertificate_institute = c.trncertificate_institute,
        //                         standard = c.trncertificate_standard,
        //                         Status = (c.trncertificate_status == 1 ? "Active" : c.trncertificate_status == 2 ? "Warning" : c.trncertificate_status == 3 ? "Expiry" : "Draft"),
        //                         trncertificate_issue_date = c.trncertificate_issue_date,
        //                         trncertificate_expiry_date = c.trncertificate_expiry_date,
        //                     }).ToList();

        //        dataTable = ToDataTable(Query);
        //    }
        //    else if (excel == "GroupCertificate")
        //    {
        //        var Query = (from c in _contextemp.TrnCertificate
        //                     join mc in _contextemp.MasCertificate
        //                     on c.certificate_id equals mc.certificate_id into certGroup
        //                     from mc in certGroup.DefaultIfEmpty()
        //                     where c.trncertificate_history == 0
        //                     select new ExportCert
        //                     {
        //                         SessionKeys.EmployeeId = c.SessionKeys.EmployeeId,
        //                         Certificate_no = c.trncertificate_num,
        //                         Certificate_name = c.trncertificate_name == "" ? mc.certificate_name : c.trncertificate_name,
        //                         Certificate_group = c.trncertificate_group == "" ? mc.certificate_groups : c.trncertificate_group,
        //                         Certificate_type = c.trncertificate_type == "" ? mc.certificate_type : c.trncertificate_type,
        //                         trncertificate_institute = c.trncertificate_institute,
        //                         standard = c.trncertificate_standard,
        //                         Status = (c.trncertificate_status == 1 ? "Active" : c.trncertificate_status == 2 ? "Warning" : c.trncertificate_status == 3 ? "Expiry" : "Draft"),
        //                         trncertificate_issue_date = c.trncertificate_issue_date,
        //                         trncertificate_expiry_date = c.trncertificate_expiry_date,
        //                     }).ToList();

        //        if (Key != "All")
        //        {
        //            Query = Query.Where(g => g.Certificate_group == Key).ToList();
        //        }

        //        dataTable = ToDataTable(Query);
        //    }
        //    else if (excel == "Registration")
        //    {
        //        var Query = _contextemp.Masemployee
        //            .Join(_contextemp.MasPosition,
        //                emp => emp.position_id,
        //                pos => pos.position_id,
        //                (emp, pos) => new { emp, pos })
        //            .Join(_contextemp.MasDepartment,
        //                join1 => join1.pos.department_id,
        //                dept => dept.department_id,
        //                (join1, dept) => new { join1.emp, join1.pos, dept })
        //            .Where(x => x.dept.company_id == Convert.ToInt32(Key))
        //            .Select(x => x.emp)
        //            .ToList();

        //        dataTable = ToDataTable(Query);
        //    }

        //    else if (excel == "Benefit")
        //    {
        //        var listCert = (from c in _contextemp.TrnCertificate
        //                        join mc in _contextemp.MasCertificate
        //                        on c.certificate_id equals mc.certificate_id into certGroup
        //                        from mc in certGroup.DefaultIfEmpty()
        //                        where c.SessionKeys.EmployeeId == Key && c.trncertificate_history == 0 && c.certificate_id != 0
        //                        select new ExportbenefitModal
        //                        {
        //                            SessionKeys.EmployeeId = c.SessionKeys.EmployeeId,
        //                            Certificate_no = c.trncertificate_num,
        //                            benefit_title = c.trncertificate_name,
        //                            benefit_type = c.trncertificate_type == "" ? mc.certificate_type : c.trncertificate_type,
        //                            benefit_status = c.trncertificate_status == 0 ? "draft" : c.trncertificate_status == 1 ? "Active" : c.trncertificate_status == 2 ? "Warning" : "Expire",
        //                            Benafit_startDate = c.trncertificate_issue_date,
        //                            Benafit_expiryDate = c.trncertificate_expiry_date,
        //                            benefit_value = mc.certificate_values == null ? 0 : mc.certificate_values,
        //                        }).ToList();

        //        var listBenefit = (from c in _contextemp.TrnBenefit
        //                           where c.SessionKeys.EmployeeId == Key
        //                           select new ExportbenefitModal
        //                           {
        //                               SessionKeys.EmployeeId = c.SessionKeys.EmployeeId,
        //                               benefit_title = c.benefit_title,
        //                               benefit_type = c.benefit_type,
        //                               benefit_status = c.benefit_status == 1 ? "Active" : "Inactive",
        //                               Benafit_startDate = c.benefit_start_date,
        //                               Benafit_expiryDate = c.benefit_expiry_date,
        //                               benefit_value = c.benefit_value == null ? 0 : c.benefit_value,
        //                           }).ToList();


        //        // Convert the lists to DataTables
        //        DataTable certTable = ToDataTable(listCert);
        //        DataTable benefitTable = ToDataTable(listBenefit);

        //        // Merge the DataTables
        //        dataTable = certTable.Copy();
        //        dataTable.Merge(benefitTable, true, MissingSchemaAction.Add);
        //    }

        //    return dataTable;
        //}

        //หาข้อมูลเข้า แปลงข้อมูลเป็น DataTable
        //private DataTable ToDataTable<T>(List<T> items)
        //{
        //    DataTable dataTable = new DataTable();
        //    PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(typeof(T));

        //    foreach (PropertyDescriptor prop in properties)
        //    {
        //        dataTable.Columns.Add(prop.Name, Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType);
        //    }

        //    foreach (T item in items)
        //    {
        //        DataRow row = dataTable.NewRow();
        //        foreach (PropertyDescriptor prop in properties)
        //        {
        //            row[prop.Name] = prop.GetValue(item) ?? DBNull.Value;
        //        }
        //        dataTable.Rows.Add(row);
        //    }

        //    return dataTable;
        //}

        //[HttpPost]
        //public IActionResult Excel(string excel, string Key)
        //{
        //    if (!string.IsNullOrEmpty(excel))
        //    {
        //        // ดึงข้อมูลจากฐานข้อมูล
        //        DataTable dataTable = GetDataFromDatabase(excel, Key);

        //        byte[] excelData;
        //        ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial;

        //        using (var package = new ExcelPackage())
        //        {
        //            ExcelWorksheet worksheet = package.Workbook.Worksheets.Add("Sheet1");

        //            // Add column headers
        //            for (int i = 0; i < dataTable.Columns.Count; i++)
        //            {
        //                worksheet.Cells[1, i + 1].Value = dataTable.Columns[i].ColumnName;
        //            }

        //            // Add data to the worksheet
        //            for (int i = 0; i < dataTable.Rows.Count; i++)
        //            {
        //                for (int j = 0; j < dataTable.Columns.Count; j++)
        //                {
        //                    var item = dataTable.Rows[i][j];
        //                    if (item is DateTime)
        //                    {
        //                        worksheet.Cells[i + 2, j + 1].Value = (DateTime)item;
        //                        worksheet.Cells[i + 2, j + 1].Style.Numberformat.Format = "dd/MM/yyyy";
        //                    }
        //                    else
        //                    {
        //                        worksheet.Cells[i + 2, j + 1].Value = item.ToString();
        //                        worksheet.Cells[i + 2, j + 1].Style.Numberformat.Format = "@";
        //                    }
        //                }
        //            }
        //            // Save the Excel package to a byte array
        //            excelData = package.GetAsByteArray();
        //        }

        //        // Define content type
        //        string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        //        // Define file name
        //        string fileName = String.Empty;
        //        switch (excel)
        //        {
        //            case "Certificate":
        //                fileName = Key + "_Certificate.xlsx";
        //                break;
        //            case "GroupCertificate":
        //                fileName = "AllCertificate.xlsx";
        //                break;
        //            case "Registration":
        //                fileName = "Employee_Registration.xlsx";
        //                break;
        //            case "Benefit":
        //                fileName = Key + "_Benefit.xlsx";
        //                break;
        //        }

        //        return File(excelData, contentType, fileName);
        //    }

        //    return View();
        //}

    }


}
