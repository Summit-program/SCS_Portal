using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;
using System.Net;
using System.Net.Mail;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class CarBookingApiController : ControllerBase
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IConfiguration _config;

        public CarBookingApiController(ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, IConfiguration config)
        {
            _tigercontext = tigercontext;
            _s1context = s1context;
            _config = config;
        }

        [HttpGet("ApproveBooking")]
        public IActionResult ApproveBooking(int id)
        {
            return ProcessBookingAction(id, "approve");
        }

        [HttpGet("RejectBooking")]
        public IActionResult RejectBooking(int id)
        {
            return ProcessBookingAction(id, "reject");
        }

        private IActionResult ProcessBookingAction(int bookingId, string action)
        {
            try
            {
                var booking = _s1context.TrnCarBooking.Find(bookingId);

                if (booking == null)
                {
                    return Content(GenerateHtmlResponse(
                        "Booking Not Found",
                        "The booking request could not be found.",
                        "error"
                    ), "text/html");
                }

                // Check if booking is still pending
                if (booking.car_booking_request_status != booking_request_status_type.pending)
                {
                    return Content(GenerateHtmlResponse(
                        "Already Processed",
                        $"This booking has already been {booking.car_booking_request_status}.",
                        "warning"
                    ), "text/html");
                }

                // Process the action
                var newStatus = action == "approve"
                    ? booking_request_status_type.approved
                    : booking_request_status_type.rejected;

                // Get approver info (person1) based on requester's group
                string approverName = "Email Action";
                int? approverId = null;

                var requester = _tigercontext.PNT_Person
                    .FirstOrDefault(p => p.PersonCode == booking.emp_id.ToString());

                if (requester != null)
                {
                    var groupName = _tigercontext.PNM_Group
                        .Where(g => g.GroupID == requester.GroupCode)
                        .Select(g => g.GroupCode)
                        .FirstOrDefault();

                    var approveGroup = _tigercontext.TAM_ApproveGroup
                        .FirstOrDefault(g => g.groupcode == groupName);

                    if (approveGroup?.personid1 != null)
                    {
                        var approver = _tigercontext.PNT_Person
                            .FirstOrDefault(p => p.PersonID == approveGroup.personid1);

                        if (approver != null)
                        {
                            approverName = $"{approver.FnameE} {approver.LnameE}";
                            if (int.TryParse(approver.PersonCode, out int empId))
                            {
                                approverId = empId;
                            }
                        }
                    }
                }

                booking.car_booking_request_status = newStatus;
                booking.car_booking_approved_by = approverId;
                booking.car_booking_approved_on = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                booking.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                booking.modified_by = approverName;

                _s1context.SaveChanges();

                // Send notification email if approved
                if (newStatus == booking_request_status_type.approved)
                {
                    SendApprovalNotification(booking);
                }

                var actionText = action == "approve" ? "approved" : "rejected";
                return Content(GenerateHtmlResponse(
                    "Success",
                    $"The car booking request has been {actionText} successfully.",
                    "success"
                ), "text/html");
            }
            catch (Exception ex)
            {
                return Content(GenerateHtmlResponse(
                    "Error",
                    $"An error occurred: {ex.Message}",
                    "error"
                ), "text/html");
            }
        }

        private void SendApprovalNotification(TrnCarBookingModel booking)
        {
            try
            {
                var emails = _s1context.Authorize
                    .Where(a => a.email_group == "ga@scseira.com" && a.is_active == true && !string.IsNullOrEmpty(a.email))
                    .Select(a => a.email)
                    .Distinct()
                    .ToList();

                if (emails.Any())
                {
                    var requester = _tigercontext.PNT_Person
                        .FirstOrDefault(p => p.PersonCode == booking.emp_id.ToString());
                    var requesterName = requester != null ? $"{requester.FnameE} {requester.LnameE}" : "User";

                    var car = _s1context.MasCar.FirstOrDefault(c => c.car_id == booking.car_id);
                    var carName = car?.car_license_plate ?? "N/A";

                    var subject = "Car Booking Approved";
                    var content = $@"
                        Car booking request has been <strong style='color:green;'>APPROVED</strong>.<br><br>
                        <strong>Requester:</strong> {requesterName}<br>
                        <strong>Title:</strong> {booking.car_booking_title}<br>
                        <strong>Car:</strong> {carName}<br>
                        <strong>From:</strong> {booking.car_booking_from:dd MMM yyyy HH:mm}<br>
                        <strong>To:</strong> {booking.car_booking_to:dd MMM yyyy HH:mm}<br><br>
                        Please ensure to return the car on time.
                    ";

                    // First email as TO, rest as CC
                    var toEmail = emails.First();
                    var ccEmails = emails.Skip(1).ToList();
                    var cc = ccEmails.Any() ? string.Join(",", ccEmails) : "";

                    SendEmail("General Administration Team", toEmail!, cc, subject, content, "Car Booking System");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to send approval notification: {ex.Message}");
            }
        }

        private void SendEmail(string dear, string email, string cc, string subject, string content, string systemName)
        {
            var smtpHost = _config["EmailSettings:SmtpHost"];
            var smtpPort = int.Parse(_config["EmailSettings:SmtpPort"]!);
            var smtpUsername = _config["EmailSettings:SmtpUsername"];
            var smtpPassword = _config["EmailSettings:SmtpPassword"];
            var fromEmail = _config["EmailSettings:FromEmail"];

            MailMessage message = new MailMessage();
            message.From = new MailAddress(fromEmail!);
            message.To.Add(email);

            if (!string.IsNullOrEmpty(cc))
            {
                string[] ccAddresses = cc.Split(',');
                foreach (var ccAddress in ccAddresses)
                {
                    message.CC.Add(ccAddress.Trim());
                }
            }

            message.Subject = subject + " | " + systemName;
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
            smtp.Host = smtpHost!;
            smtp.Port = smtpPort;
            smtp.EnableSsl = true;
            smtp.UseDefaultCredentials = false;
            smtp.Credentials = new NetworkCredential(smtpUsername, smtpPassword);
            smtp.Send(message);
        }

        private string GenerateHtmlResponse(string title, string message, string type)
        {
            var color = type switch
            {
                "success" => "#28a745",
                "error" => "#dc3545",
                "warning" => "#ffc107",
                _ => "#007bff"
            };

            var icon = type switch
            {
                "success" => "✓",
                "error" => "✗",
                "warning" => "⚠",
                _ => "ℹ"
            };

            return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <title>{title}</title>
    <style>
        body {{
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif;
            display: flex;
            justify-content: center;
            align-items: center;
            min-height: 100vh;
            margin: 0;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
        }}
        .container {{
            background: white;
            padding: 40px;
            border-radius: 10px;
            box-shadow: 0 10px 40px rgba(0,0,0,0.1);
            max-width: 500px;
            text-align: center;
        }}
        .icon {{
            width: 80px;
            height: 80px;
            border-radius: 50%;
            background: {color};
            color: white;
            display: flex;
            align-items: center;
            justify-content: center;
            font-size: 48px;
            margin: 0 auto 20px;
        }}
        h1 {{
            color: #333;
            margin-bottom: 10px;
            font-size: 28px;
        }}
        p {{
            color: #666;
            font-size: 16px;
            line-height: 1.5;
        }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='icon'>{icon}</div>
        <h1>{title}</h1>
        <p>{message}</p>
    </div>
</body>
</html>";
        }
    }
}