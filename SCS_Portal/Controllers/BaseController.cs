using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace SCS_Portal.Controllers
{
    public class BaseController : Controller
    {
        private readonly ApplicationDBContext _contextemp;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;

        // Lazy-resolved Data Protection for cookie encryption (avoids constructor changes in all child controllers)
        private IDataProtector? _cookieProtector;
        protected IDataProtector CookieProtector => _cookieProtector ??=
            HttpContext.RequestServices.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("SCS_Portal.RememberMe.v1");

        public BaseController(IConfiguration config, ApplicationDBContext contextemp, S1DigitalizeDBContext s1context)
        {
            _contextemp = contextemp;
            _config = config;
            _s1context = s1context;
        }

        public IActionResult SetSession(string con, string ac, string eid, string id, string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                {
                    // Store employee_id as integer in session
                    HttpContext.Session.SetString("employee_id", eid);
                }
                else
                {
                    // Store with custom key name, convert int to string
                    HttpContext.Session.SetString(text, eid.ToString());
                }

                return RedirectToAction(ac, con, new { id = id });
            }
            catch (Exception ex)
            {
                //writeEventLog(ex.Message);
                return RedirectToAction("Login", "Home");
            }
        }
        protected bool SetLoginNameInViewData()
        {
            var employee_id = HttpContext.Session.GetString("employee_id");

            // If session is empty, check for Remember Me cookie
            if (string.IsNullOrEmpty(employee_id))
            {
                if (HttpContext.Request.Cookies.TryGetValue("employee_id", out var cookieValue)
                    && !string.IsNullOrEmpty(cookieValue))
                {
                    try
                    {
                        employee_id = CookieProtector.Unprotect(cookieValue);
                        // Restore session from cookie
                        HttpContext.Session.SetString("employee_id", employee_id);
                    }
                    catch
                    {
                        // Cookie was tampered with or from old unencrypted format — delete it
                        Response.Cookies.Delete("employee_id");
                    }
                }
            }

            var employee = _contextemp.PNT_Person
                .Where(emp => emp.ResignStatus == true)  // Only active employees
                .Join(_contextemp.PNM_Dept,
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
                // Query admin AFTER checking employee is not null
                var admin = _s1context.MasAuthorize
                    .Where(s => s.personID == employee.Employee.PersonID
                            && s.is_active == true
                            && (s.role == "Admin" || s.role == "User"))
                    .FirstOrDefault();
                ViewData["name_en"] = employee.Employee.FnameE + " " + employee.Employee.LnameE;
                ViewData["employee_id"] = employee.Employee.PersonCode;
                ViewData["dept"] = employee.Department.deptName;
                ViewData["position"] = employee.Employee.PositionID;
                ViewData["group"] = employee.Employee.GroupCode;

                if (admin != null)
                {
                    ViewData["role"] = "Admin";
                } 
                else
                {
                    ViewData["role"] = "User";
                }

                    // Check if user is an approver in TAM_ApproveGroup
                    var personId = employee.Employee.PersonID;
                var isApprover = _contextemp.TAM_ApproveGroup
                    .Any(g => g.personid1 == personId);
                ViewData["IsApprover"] = isApprover;


                if (employee.Employee.PersonPic != null && employee.Employee.PersonPic.Length > 0)
                {
                    string base64String = Convert.ToBase64String(employee.Employee.PersonPic);
                    ViewData["profile_pic"] = $"data:image/jpeg;base64,{base64String}";
                }
                    
                ViewBag.employee_id = employee.Employee.PersonCode;

                SetNotification();
                return false;
            }
            else
            {
                return true;
            }
        }


        protected void SetNotification()
        {
            var isApprover = ViewData["IsApprover"] != null && (bool)ViewData["IsApprover"] == true;
            var isAdmin = ViewData["role"]?.ToString() == "Admin";
            var isGA = ViewData["dept"]?.ToString() == "General Administration";

            var approverEmpId = HttpContext.Session.GetString("employee_id");
            int currentEmpId = 0;
            if (!string.IsNullOrEmpty(approverEmpId))
            {
                int.TryParse(approverEmpId, out currentEmpId);
            }

            // ADMIN: Show ALL notifications
            if (isAdmin)
            {
                // All pending room bookings
                var countPendingBooking = _s1context.TrnBooking
                    .Join(_s1context.MasMeetingRoom,
                        booking => booking.meeting_room_id,
                        room => room.meeting_room_id,
                        (booking, room) => new { booking, room })
                    .Where(x => x.booking.booking_request_status == booking_request_status_type.pending
                        && x.room.meeting_room_isactive == true)
                    .Count();

                ViewBag.pendingBookingNoti = countPendingBooking;

                // Show car requests the admin can approve (only if they're also an approver)
                int countPendingCarBooking = 0;
                if (isApprover && !string.IsNullOrEmpty(approverEmpId))
                {
                    var approverPerson = _contextemp.PNT_Person
                        .FirstOrDefault(p => p.PersonCode == approverEmpId);

                    if (approverPerson != null)
                    {
                        var approverPersonId = approverPerson.PersonID;

                        // Find all approval groups where this user is the approver (person1)
                        var approveGroups = _contextemp.TAM_ApproveGroup
                            .Where(g => g.personid1 == approverPersonId)
                            .ToList();

                        // Get all employee IDs from groups this approver manages
                        var allGroupEmpIds = new List<int>();
                        foreach (var group in approveGroups)
                        {
                            var groupId = _contextemp.PNM_Group
                                .Where(g => g.GroupCode == group.groupcode)
                                .Select(g => g.GroupID)
                                .FirstOrDefault();

                            var groupEmpIds = _contextemp.PNT_Person
                                .Where(p => p.GroupCode == groupId && p.PersonCode != null)
                                .Select(p => p.PersonCode)
                                .ToList()
                                .Where(code => int.TryParse(code, out _))
                                .Select(code => int.Parse(code!))
                                .ToList();

                            allGroupEmpIds.AddRange(groupEmpIds);
                        }
                        allGroupEmpIds = allGroupEmpIds.Distinct().ToList();

                        // Count pending car bookings from employees this approver manages
                        countPendingCarBooking = _s1context.TrnCarBooking
                            .Join(_s1context.MasCar,
                                booking => booking.car_id,
                                car => car.car_id,
                                (booking, car) => new { booking, car })
                            .Where(x => x.booking.car_booking_request_status == booking_request_status_type.pending
                                && x.car.car_isactive == true
                                && allGroupEmpIds.Contains(x.booking.emp_id))
                            .Count();
                    }
                }
                // If admin is not an approver, they can't approve any car bookings, so show 0

                ViewBag.carPendingBookingNoti = countPendingCarBooking;

                // Cars needing maintenance by DATE
                var carsNeedingMaintenanceDateIds = _s1context.TrnCarBooking
                    .Join(_s1context.MasCar,
                        booking => booking.car_id,
                        car => car.car_id,
                        (booking, car) => new { booking, car })
                    .Where(x => x.booking.car_mileage_after > 0
                        && x.car.car_next_maintenance.HasValue
                        && x.car.car_next_maintenance <= DateOnly.FromDateTime(DateTime.Today)
                        && x.car.car_isactive == true)
                    .Select(x => x.car.car_id)
                    .Distinct()
                    .ToList();

                // Cars needing maintenance by MILEAGE
                var carsNeedingMaintenanceMileageIds = _s1context.TrnCarBooking
                    .Join(_s1context.MasCar,
                        booking => booking.car_id,
                        car => car.car_id,
                        (booking, car) => new { booking, car })
                    .Where(x => x.booking.car_mileage_after > 0
                        && x.car.car_next_maintenance_mileage.HasValue
                        && x.booking.car_mileage_after >= x.car.car_next_maintenance_mileage
                        && x.car.car_isactive == true)
                    .Select(x => x.car.car_id)
                    .Distinct()
                    .ToList();

                // COMBINE and count UNIQUE cars
                var combinedMaintenanceCount = carsNeedingMaintenanceDateIds
                    .Union(carsNeedingMaintenanceMileageIds)
                    .Distinct()
                    .Count();

                ViewBag.carNeedMaintenanceNoti = combinedMaintenanceCount;

                var pendingCarBookingAdminPanel = _s1context.TrnCarBooking
                    .Where(b => b.car_booking_request_status == booking_request_status_type.pending)
                    .Count();

                ViewBag.pendingCarAdmin = pendingCarBookingAdminPanel;

                // Count overdue car bookings (approved, past end time, not returned)
                var countCarNotReturned = _s1context.TrnCarBooking
                    .Where(b => b.car_returned_date == null
                        && DateTime.Now > b.car_booking_to
                        && b.car_booking_request_status == booking_request_status_type.approved)
                    .Count();

                ViewBag.carNotReturnedNoti = countCarNotReturned;
            }
            // APPROVER (non-admin): Show only their group's requests + their own
            else if (isApprover)
            {
                // Show car requests the admin can approve (only if they're also an approver)
                int countPendingCarBooking = 0;
                int countCarNotReturned = 0;
                if (isApprover && !string.IsNullOrEmpty(approverEmpId))
                {
                    var approverPerson = _contextemp.PNT_Person
                        .FirstOrDefault(p => p.PersonCode == approverEmpId);

                    if (approverPerson != null)
                    {
                        var approverPersonId = approverPerson.PersonID;

                        // Find all approval groups where this user is the approver (person1)
                        var approveGroups = _contextemp.TAM_ApproveGroup
                            .Where(g => g.personid1 == approverPersonId)
                            .ToList();

                        // Get all employee IDs from groups this approver manages
                        var allGroupEmpIds = new List<int>();
                        foreach (var group in approveGroups)
                        {
                            var groupId = _contextemp.PNM_Group
                                .Where(g => g.GroupCode == group.groupcode)
                                .Select(g => g.GroupID)
                                .FirstOrDefault();

                            var groupEmpIds = _contextemp.PNT_Person
                                .Where(p => p.GroupCode == groupId && p.PersonCode != null)
                                .Select(p => p.PersonCode)
                                .ToList()
                                .Where(code => int.TryParse(code, out _))
                                .Select(code => int.Parse(code!))
                                .ToList();

                            allGroupEmpIds.AddRange(groupEmpIds);
                        }
                        allGroupEmpIds = allGroupEmpIds.Distinct().ToList();

                        // Count pending car bookings from employees this approver manages
                        countPendingCarBooking = _s1context.TrnCarBooking
                            .Join(_s1context.MasCar,
                                booking => booking.car_id,
                                car => car.car_id,
                                (booking, car) => new { booking, car })
                            .Where(x => x.booking.car_booking_request_status == booking_request_status_type.pending
                                && x.car.car_isactive == true
                                && allGroupEmpIds.Contains(x.booking.emp_id))
                            .Count();

                        // Count overdue car bookings from employees this approver manages
                        countCarNotReturned = _s1context.TrnCarBooking
                            .Where(b => b.car_returned_date == null
                                && DateTime.Now > b.car_booking_to
                                && b.car_booking_request_status == booking_request_status_type.approved
                                && allGroupEmpIds.Contains(b.emp_id))
                            .Count();
                    }
                }

                ViewBag.pendingBookingNoti = 0; // Approvers don't see room booking notifications
                ViewBag.carPendingBookingNoti = countPendingCarBooking;
                ViewBag.carNeedMaintenanceNoti = 0; // Approvers don't see maintenance notifications
                ViewBag.carNotReturnedNoti = countCarNotReturned;
            }
            // GA (non-admin, non-approver): Show room + maintenance notifications
            else if (isGA)
            {
                var countPendingBooking = _s1context.TrnBooking
                    .Join(_s1context.MasMeetingRoom,
                        booking => booking.meeting_room_id,
                        room => room.meeting_room_id,
                        (booking, room) => new { booking, room })
                    .Where(x => x.booking.booking_request_status == booking_request_status_type.pending
                        && x.room.meeting_room_isactive == true)
                    .Count();

                ViewBag.pendingBookingNoti = countPendingBooking;
                ViewBag.carPendingBookingNoti = 0;

                // Cars needing maintenance by DATE
                var carsNeedingMaintenanceDateIds = _s1context.TrnCarBooking
                    .Join(_s1context.MasCar,
                        booking => booking.car_id,
                        car => car.car_id,
                        (booking, car) => new { booking, car })
                    .Where(x => x.booking.car_mileage_after > 0
                        && x.car.car_next_maintenance.HasValue
                        && x.car.car_next_maintenance <= DateOnly.FromDateTime(DateTime.Today)
                        && x.car.car_isactive == true)
                    .Select(x => x.car.car_id)
                    .Distinct()
                    .ToList();

                // Cars needing maintenance by MILEAGE
                var carsNeedingMaintenanceMileageIds = _s1context.TrnCarBooking
                    .Join(_s1context.MasCar,
                        booking => booking.car_id,
                        car => car.car_id,
                        (booking, car) => new { booking, car })
                    .Where(x => x.booking.car_mileage_after > 0
                        && x.car.car_next_maintenance_mileage.HasValue
                        && x.booking.car_mileage_after >= x.car.car_next_maintenance_mileage
                        && x.car.car_isactive == true)
                    .Select(x => x.car.car_id)
                    .Distinct()
                    .ToList();

                var combinedMaintenanceCount = carsNeedingMaintenanceDateIds
                    .Union(carsNeedingMaintenanceMileageIds)
                    .Distinct()
                    .Count();

                ViewBag.carNeedMaintenanceNoti = combinedMaintenanceCount;
                ViewBag.carNotReturnedNoti = 0;
            }
            // Regular users: No notifications
            else
            {
                ViewBag.pendingBookingNoti = 0;
                ViewBag.carPendingBookingNoti = 0;
                ViewBag.carNeedMaintenanceNoti = 0;
                ViewBag.carNotReturnedNoti = 0;
            }

            // show on all dept
            var employee_id_str = HttpContext.Session.GetString("employee_id");

            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                ViewBag.countUserCarNotReturned = 0;
            }
            else
            {
                var countUserCarNotReturned = _s1context.TrnCarBooking
                    .Where(c => c.car_returned_date == null
                        && DateTime.Now > c.car_booking_to
                        && c.car_booking_request_status == booking_request_status_type.approved
                        && c.emp_id == employee_id)
                    .Count();

                ViewBag.countUserCarNotReturned = countUserCarNotReturned;
            }
        }

        protected void SendEmail(string dear, string email, string cc, string subject, string content, string systemName)
        {
            // Get email settings from appsettings.json
            var smtpHost = _config["EmailSettings:SmtpHost"];
            var smtpPort = int.Parse(_config["EmailSettings:SmtpPort"]);
            var smtpUsername = _config["EmailSettings:SmtpUsername"];
            var smtpPassword = _config["EmailSettings:SmtpPassword"];
            var fromEmail = _config["EmailSettings:FromEmail"];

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
            string htmlBody = string.Format(@"<!DOCTYPE html>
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
            message.Body = htmlBody;
            message.IsBodyHtml = true;

            SmtpClient smtp = new SmtpClient();
            smtp.Host = smtpHost;
            smtp.Port = smtpPort;
            smtp.EnableSsl = true;
            smtp.UseDefaultCredentials = false;
            smtp.Credentials = new NetworkCredential(smtpUsername, smtpPassword);
            smtp.Send(message);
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
                var username = HttpContext.Session.GetString("employee_id");
                var ipAddress = HttpContext.Connection.RemoteIpAddress;
                var forwardedIpAddress = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
                var clientIpAddress = !string.IsNullOrEmpty(forwardedIpAddress) ? forwardedIpAddress : ipAddress.ToString();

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
        //                     where c.employee_id == Key && c.trncertificate_history == 0
        //                     select new ExportCert
        //                     {
        //                         employee_id = c.employee_id,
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
        //                         employee_id = c.employee_id,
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
        //                        where c.employee_id == Key && c.trncertificate_history == 0 && c.certificate_id != 0
        //                        select new ExportbenefitModal
        //                        {
        //                            employee_id = c.employee_id,
        //                            Certificate_no = c.trncertificate_num,
        //                            benefit_title = c.trncertificate_name,
        //                            benefit_type = c.trncertificate_type == "" ? mc.certificate_type : c.trncertificate_type,
        //                            benefit_status = c.trncertificate_status == 0 ? "draft" : c.trncertificate_status == 1 ? "Active" : c.trncertificate_status == 2 ? "Warning" : "Expire",
        //                            Benafit_startDate = c.trncertificate_issue_date,
        //                            Benafit_expiryDate = c.trncertificate_expiry_date,
        //                            benefit_value = mc.certificate_values == null ? 0 : mc.certificate_values,
        //                        }).ToList();

        //        var listBenefit = (from c in _contextemp.TrnBenefit
        //                           where c.employee_id == Key
        //                           select new ExportbenefitModal
        //                           {
        //                               employee_id = c.employee_id,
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
