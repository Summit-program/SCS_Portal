using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Globalization;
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

        public BaseController(IConfiguration config, ApplicationDBContext contextemp)
        {
            _contextemp = contextemp;
            _config = config;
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
                writeEventLog(ex.Message);
                return RedirectToAction("Error", "Home");
            }
        }
        protected bool SetLoginNameInViewData()
        {
            var employee_id = HttpContext.Session.GetString("employee_id");

            // If session is empty, check for Remember Me cookie
            if (string.IsNullOrEmpty(employee_id))
            {
                if (HttpContext.Request.Cookies.TryGetValue("employee_id", out var cookieValue))
                {
                    employee_id = cookieValue;
                    // Restore session from cookie
                    HttpContext.Session.SetString("employee_id", employee_id);
                }
            }

            var employee = _contextemp.PNT_Person
                //.Join(_contextemp.MasPosition, emp => emp.position_id, pos => pos.position_id, (emp, pos) => new { emp, pos })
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
                ViewData["name_en"] = employee.Employee.FnameE + " " + employee.Employee.LnameE;
                ViewData["employee_id"] = employee.Employee.PersonCode;
                ViewData["dept"] = employee.Department.deptName;

                if (employee.Employee.PersonPic != null && employee.Employee.PersonPic.Length > 0)
                {
                    string base64String = Convert.ToBase64String(employee.Employee.PersonPic);
                    ViewData["profile_pic"] = $"data:image/jpeg;base64,{base64String}";
                }
                    
                ViewBag.employee_id = employee.Employee.PersonCode;

                //ViewBag.ListHOD = _contextemp.Masemployee.Where(e => e.status_active == true).ToList();
                //ViewBag.permisCert = _contextemp.MasCertPermission.ToList();

                //SetNotification();
                return false;
            }
            else
            {
                return true;
            }
        }


        //protected void SetNotification()
        //{
        //    string? employee_id = ViewData["employee_id"] as string;

        //    //******* Start Notification Leave ******************//
        //    var checkRole = _contextemp.Masemployee.Select(e => e.report_to).ToList();

        //    var IDHR = _contextemp.Masemployee
        //        .Join(_contextemp.MasPosition, emp => emp.position_id, pos => pos.position_id, (emp, pos) => new { emp, pos })
        //        .Join(_contextemp.MasDepartment, join1 => join1.pos.department_id, dept => dept.department_id, (join1, dept) => new { join1.emp, join1.pos, dept })
        //        .Where(e => e.dept.department_id == 30 && e.dept.company_id == 1)
        //        .Select(e => e.emp.employee_id)
        //        .ToList();

        //    var Role = IDHR.Contains(employee_id) ? "HR" : checkRole.Contains(employee_id) ? "HOD" : "Employee";

        //    if (Role == "HOD")
        //    {
        //        //------- LEAVE -------//
        //        var emp_report = _contextemp.Masemployee
        //            .Where(e => e.status_active == true && e.report_to == employee_id)
        //            .Select(e => e.employee_id)
        //            .ToList();

        //        ViewBag.leavenoti = _contextemp.TrnLeave
        //            .Join(_contextemp.TrnLeaveRemain,
        //                  detail => detail.leaveremain_id,
        //                  remain => remain.leaveremain_id,
        //                  (detail, remain) => new { detail, remain })
        //            .Count(x => x.detail.leave_status == "pendingHOD" && emp_report.Contains(x.remain.employee_id))
        //            .ToString();

        //        ////------- TIME & SHIFT -------//
        //        //int timeReq = _contextemp.TrnTimeRequest
        //        //    .Count(r => r.timerequest_approval_status == "Request" && emp_report.Contains(r.employee_id));

        //        //ViewBag.timenoti = timeReq.ToString();



        //        ////------- PErmit -------//
        //        //int permitCount = _contextemp.TrnPermitRequest
        //        //    .Count(p => p.permitrequest_status == "PendingHOD" && emp_report.Contains(p.employee_id));

        //        //ViewBag.Permitnoti = permitCount.ToString();
        //    }
        //    else if (Role == "HR")
        //    {
        //        //------- LEAVE -------//
        //        ViewBag.leavenoti = _contextemp.TrnLeave
        //            .Where(e => e.leave_status == "HODApproved")
        //            .Count()
        //            .ToString();

        //        ////------- TIME & SHIFT -------//
        //        //int timeReq = _contextemp.TrnTimeRequest
        //        //    .Count(r => r.timerequest_approval_status == "HOD Approved");

        //        //int shiftReq = _contextemp.TrnShiftRequest
        //        //    .Count(r => r.shiftrequest_approval_status == "HOD Approved");

        //        //ViewBag.timenoti = (shiftReq).ToString();

        //        //------- PErmit -------//
        //        var emp_report = _contextemp.Masemployee
        //            .Where(e => e.status_active == true && e.report_to == employee_id)
        //            .Select(e => e.employee_id)
        //            .ToList();
        //        //int permitCount = _contextemp.TrnPermitRequest
        //        //  .Count(p => p.permitrequest_status == "PendingHOD" && emp_report.Contains(p.employee_id));

        //        //int hrpermitCount = _contextemp.TrnPermitRequest
        //        //  .Count(p => p.permitrequest_status == "HOD Approved");

        //        //ViewBag.Permitnoti = (hrpermitCount).ToString();
        //    }
        //}

        protected void SentMail(string dear, string email, string cc, string subject, string contant)
        {
            MailMessage message = new MailMessage();
            message.From = new MailAddress("helpdos@dexon-technology.com");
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

            message.Subject = subject + " | HR Management Systems";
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
                                                                                    DOS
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
                                                                    DEXON OMNIA SYSTEM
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
                </html>", dear, contant);
            message.Body = htmlBody;
            message.IsBodyHtml = true;

            SmtpClient smtp = new SmtpClient();
            smtp.Host = "email-smtp.ap-southeast-1.amazonaws.com";
            smtp.Port = 587;
            smtp.EnableSsl = true;
            smtp.UseDefaultCredentials = false;
            smtp.Credentials = new NetworkCredential("AKIAXJYY7PZO6IUW26MR", "BFwc7/81bMFVebjGLu4FEu9bv27wf9NS6CnVpdF0BPrn");
            smtp.Send(message);
        }
        protected void SentMailLink(string dear, string email, string cc, string subject, string contant, string link, string textlink, string filename)
        {
            MailMessage message = new MailMessage();
            message.From = new MailAddress("helpdos@dexon-technology.com");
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

            message.Subject = subject + " | HR Management Systems";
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
                                                                                    DOS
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
                                                                <table cellspacing=""0"" cellpadding=""6"">
                                                                    <tbody>
                                                                        <tr>
                                                                            <td bgcolor=""#0074a5"" style=""color:white;border-radius:5px;padding:8px 20px;"">
                                                                            <p style=""color:white;font-size:12px;display:inline;margin:0;padding:0 5px;line-height:18px;"">
                                                                                <a href=""{2}"" style=""color:#FFF;text-decoration:none;"">{3}
                                                                            </p>
                                                                            </td>
                                                                        </tr>
                                                                    </tbody>
                                                                </table>
                                                            </tr>
                                                            <tr>
                                                                <td style=""font-size:12px;color:#848484;text-align: right;"">
                                                                    <br>
                                                                    <hr>
                                                                    DEXON OMNIA SYSTEM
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
                </html>", dear, contant, link, textlink);
            message.Body = htmlBody;
            message.IsBodyHtml = true;

            // แนบไฟล์ PDF
            if (filename != "")
            {
                string pdfFilePath = @"C:\File\CrystalReport\" + filename + ".pdf";
                Attachment pdfAttachment = new Attachment(pdfFilePath, MediaTypeNames.Application.Pdf);
                message.Attachments.Add(pdfAttachment);
            }

            SmtpClient smtp = new SmtpClient();
            smtp.Host = "email-smtp.ap-southeast-1.amazonaws.com";
            smtp.Port = 587;
            smtp.EnableSsl = true;
            smtp.UseDefaultCredentials = false;
            smtp.Credentials = new NetworkCredential("AKIAXJYY7PZO6IUW26MR", "BFwc7/81bMFVebjGLu4FEu9bv27wf9NS6CnVpdF0BPrn");
            smtp.Send(message);
        }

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
            StreamWriter sw = null;
            try
            {
                //SET IP ADDRESS
                var username = HttpContext.Session.GetString("employee_id");
                var ipAddress = HttpContext.Connection.RemoteIpAddress;
                var forwardedIpAddress = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
                var clientIpAddress = !string.IsNullOrEmpty(forwardedIpAddress) ? forwardedIpAddress : ipAddress.ToString();

                string Date = System.DateTime.Now.ToString("dd-MM-yyyy");
                sw = new StreamWriter("C:\\Logs\\Personnel\\" + Date + ".txt", true);
                sw.WriteLine(DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss") + " : " + username + "[" + clientIpAddress + "]" + "::" + Message);
                sw.Flush();
                sw.Close();
            }
            catch (Exception ex)
            {
                string Date = System.DateTime.Now.ToString("dd-MM-yyyy");
                sw = new StreamWriter("C:\\Logs\\Personnel\\" + Date + ".txt", true);
                sw.WriteLine(DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss") + " : " + ex);
                sw.Flush();
                sw.Close();
            }
        }
        protected void ServiceExportPDF(string filename, string datetime, string parameter1, string parameter2, string parameter3, string parameter4, string parameter5, string parameter6, string parameter7, string dbname)
        {
            // ระบุ path ที่ตั้งอยู่ของ service.exe
            string servicePath = @"C:\ServiceExportPDF\ServiceExportPDF.exe";
            //string servicePath = @"D:\ServiceExportPDF\ServiceExportPDF\bin\Release\ServiceExportPDF.exe";

            string arguments = $"{filename} {datetime} {parameter1} {parameter2} {parameter3} {parameter4} {parameter5} {parameter6} {parameter7} {dbname}";

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = servicePath,
                Arguments = arguments,
                CreateNoWindow = true, // ไม่แสดงหน้าต่างของ process
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (Process process = new Process { StartInfo = psi })
            {
                // เริ่มต้น service
                process.Start();

                // รอให้ .exe ทำงานเสร็จ
                process.WaitForExit();

                // ตัวอย่าง: รอให้ process ทำงานเสร็จและดึง output
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
            }
        }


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
