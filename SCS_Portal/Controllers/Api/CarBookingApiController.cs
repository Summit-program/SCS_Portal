using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/car-booking")]
    [ApiController]
    public class CarBookingApiController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IDataTableService _dataTableService;

        public CarBookingApiController(
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            IConfiguration config,
            IDataTableService dataTableService)
            : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _s1context = s1context;
            _dataTableService = dataTableService;
        }

        #region DataTable Endpoints

        [HttpGet("datatable")]
        public IActionResult GetCarBookings(
            string status = "pending",
            int page = 1,
            int pageSize = 10,
            string sortCol = "car_booking_id",
            string sortDir = "desc",
            int? empId = null,
            bool filterByApprover = false,
            bool notReturned = false,
            string? search = null)
        {
            try
            {
                if (!Enum.TryParse<booking_request_status_type>(status, true, out var statusType))
                {
                    return BadRequest(new { success = false, message = "Invalid status" });
                }

                var currentUserEmpId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                decimal? currentUserPersonId = null;

                if (!string.IsNullOrEmpty(currentUserEmpId))
                {
                    currentUserPersonId = _tigercontext.PNT_Person
                        .Where(p => p.PersonCode == currentUserEmpId)
                        .Select(p => p.PersonID)
                        .FirstOrDefault();
                }

                var query = _s1context.TrnCarBooking.AsNoTracking()
                    .Where(b => b.car_booking_request_status == statusType);

                if (notReturned)
                {
                    query = query.Where(b => b.car_mileage_after == 0 && b.car_returned_date == null && b.car_booking_to < DateTimeHelper.NowUnspecified);
                }

                if (empId.HasValue)
                {
                    query = query.Where(b => b.emp_id == empId.Value);
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var matchingCarIds = _s1context.MasCar
                        .Where(c => c.car_make.Contains(search) ||
                                    c.car_model.Contains(search) ||
                                    c.car_license_plate.Contains(search) ||
                                    (c.car_color != null && c.car_color.Contains(search)) ||
                                    (c.car_vin != null && c.car_vin.Contains(search)))
                        .Select(c => c.car_id)
                        .ToList();

                    var matchingPersonCodes = _tigercontext.PNT_Person
                        .Where(p => p.PersonCode != null &&
                            ((p.FnameE + " " + p.LnameE).Contains(search) ||
                             (p.FnameT + " " + p.LnameT).Contains(search)))
                        .Select(p => p.PersonCode)
                        .ToList();

                    var matchingEmpIds = matchingPersonCodes
                        .Select(code => int.TryParse(code, out var id) ? id : 0)
                        .Where(id => id > 0)
                        .ToList();

                    query = query.Where(b =>
                        b.car_booking_title.Contains(search) ||
                        (b.car_booking_reason != null && b.car_booking_reason.Contains(search)) ||
                        matchingCarIds.Contains(b.car_id) ||
                        matchingEmpIds.Contains(b.emp_id) ||
                        (b.car_booking_approved_by.HasValue && matchingEmpIds.Contains(b.car_booking_approved_by.Value)));
                }

                if (filterByApprover)
                {
                    var approverEmpId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                    if (!string.IsNullOrEmpty(approverEmpId))
                    {
                        var approverPerson = _tigercontext.PNT_Person
                            .FirstOrDefault(p => p.PersonCode == approverEmpId);

                        if (approverPerson != null && int.TryParse(approverEmpId, out int currentEmpId))
                        {
                            var approverPersonId = approverPerson.PersonID;

                            var approveGroups = _tigercontext.TAM_ApproveGroup
                                .Where(g => g.personid1 == approverPersonId)
                                .ToList();

                            var allGroupEmpIds = new List<int>();
                            foreach (var group in approveGroups)
                            {
                                var groupId = _tigercontext.PNM_Group
                                    .Where(g => g.GroupCode == group.groupcode)
                                    .Select(g => g.GroupID)
                                    .FirstOrDefault();

                                var groupEmpIds = _tigercontext.PNT_Person
                                    .Where(p => p.GroupCode == groupId && p.PersonCode != null)
                                    .Select(p => p.PersonCode)
                                    .ToList()
                                    .Where(code => int.TryParse(code, out _))
                                    .Select(code => int.Parse(code!))
                                    .ToList();

                                allGroupEmpIds.AddRange(groupEmpIds);
                            }
                            allGroupEmpIds = allGroupEmpIds.Distinct().ToList();

                            query = query.Where(b => allGroupEmpIds.Contains(b.emp_id) || b.emp_id == currentEmpId);
                        }
                    }
                }

                var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);
                var bookings = result.Data;

                var carIds = bookings.Select(b => b.car_id).Distinct().ToList();
                var cars = _s1context.MasCar
                    .Where(c => carIds.Contains(c.car_id))
                    .ToDictionary(c => c.car_id, c => new { c.car_make, c.car_model, c.car_license_plate });

                var empCodes = bookings
                    .Select(b => b.emp_id.ToString())
                    .Union(bookings.Where(b => b.car_booking_approved_by.HasValue).Select(b => b.car_booking_approved_by!.Value.ToString()))
                    .Distinct()
                    .ToList();
                var employees = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode != null && p.ResignStatus == true && p.ChkDeletePerson == true && empCodes.Contains(p.PersonCode))
                    .AsEnumerable()
                    .Where(p => int.TryParse(p.PersonCode, out _))
                    .GroupBy(p => int.Parse(p.PersonCode!))
                    .ToDictionary(g => g.Key, g => new {
                        Name = (g.First().FnameE + " " + g.First().LnameE).Trim(),
                        GroupCode = g.First().GroupCode
                    });

                var canApproveMap = new Dictionary<int, bool>();

                if (currentUserPersonId.HasValue)
                {
                    var approveGroups = _tigercontext.TAM_ApproveGroup
                        .Where(g => g.personid1 == currentUserPersonId.Value)
                        .ToList();

                    var approverGroupIds = new List<decimal>();
                    foreach (var group in approveGroups)
                    {
                        var groupId = _tigercontext.PNM_Group
                            .Where(g => g.GroupCode == group.groupcode)
                            .Select(g => g.GroupID)
                            .FirstOrDefault();

                        if (groupId != 0)
                        {
                            approverGroupIds.Add(groupId);
                        }
                    }

                    foreach (var booking in bookings)
                    {
                        if (employees.TryGetValue(booking.emp_id, out var empInfo))
                        {
                            canApproveMap[booking.car_booking_id] = approverGroupIds.Contains(empInfo.GroupCode);
                        }
                        else
                        {
                            canApproveMap[booking.car_booking_id] = false;
                        }
                    }
                }

                var requesterGroupCodes = employees.Values.Select(e => e.GroupCode).Distinct().ToList();
                var groupCodeMap = _tigercontext.PNM_Group
                    .Where(g => requesterGroupCodes.Contains(g.GroupID))
                    .ToDictionary(g => g.GroupID, g => g.GroupCode);

                var groupCodesForApproval = groupCodeMap.Values.Distinct().ToList();
                var approvalGroupMap = _tigercontext.TAM_ApproveGroup
                    .Where(g => groupCodesForApproval.Contains(g.groupcode))
                    .ToDictionary(g => g.groupcode, g => g.personid1);

                var approverPersonIds = approvalGroupMap.Values.Distinct().ToList();
                var approverNames = _tigercontext.PNT_Person
                    .Where(p => approverPersonIds.Contains(p.PersonID))
                    .ToDictionary(p => p.PersonID, p => (p.FnameE + " " + p.LnameE).Trim());

                var now = DateTime.Now;
                var data = bookings.Select(b =>
                {
                    var car = cars.GetValueOrDefault(b.car_id);
                    var isReturnLate = b.car_returned_date > b.car_booking_to;
                    var isCompleted = b.car_mileage_after > 0;
                    var isOverdue = b.car_mileage_after == 0 && b.car_booking_to < now;
                    var isOngoing = b.car_booking_from <= now && b.car_booking_to >= now && b.car_mileage_after == 0;
                    var isFuture = b.car_booking_from > now;
                    var canUpdateReturn = b.car_mileage_after == 0 && b.car_booking_from <= now;
                    var usedMileage = b.car_mileage_after - b.car_mileage_before > 0 ? b.car_mileage_after - b.car_mileage_before : 0;
                    var canApprove = canApproveMap.GetValueOrDefault(b.car_booking_id, false);

                    return new
                    {
                        car_booking_id = b.car_booking_id,
                        car_booking_title = b.car_booking_title,
                        car_name = car != null ? $"{car.car_make} {car.car_model}" : "N/A",
                        car_plate = car?.car_license_plate ?? "N/A",
                        car_full = car != null ? $"{car.car_license_plate} - {car.car_make} {car.car_model}" : "N/A",
                        car_booking_from = b.car_booking_from.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                        car_booking_from_raw = b.car_booking_from,
                        car_booking_to = b.car_booking_to.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                        car_booking_to_raw = b.car_booking_to,
                        car_booking_reason = b.car_booking_reason,
                        car_returned_date = b.car_returned_date?.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                        car_mileage_before = b.car_mileage_before,
                        car_mileage_after = b.car_mileage_after,
                        used_mileage = usedMileage,
                        emp_id = b.emp_id,
                        emp_name = employees.GetValueOrDefault(b.emp_id)?.Name ?? b.created_by ?? "Unknown",
                        car_booking_approved_by = b.car_booking_approved_by,
                        approver_name = b.car_booking_approved_by.HasValue && employees.ContainsKey(b.car_booking_approved_by.Value)
                            ? employees[b.car_booking_approved_by.Value].Name
                            : "Unknown",
                        car_booking_approved_on = b.car_booking_approved_on?.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                        can_cancel = b.car_booking_from > now,
                        can_edit = b.car_booking_to > now,
                        can_update_return = canUpdateReturn,
                        designated_approver = employees.TryGetValue(b.emp_id, out var reqEmp)
                            && groupCodeMap.TryGetValue(reqEmp.GroupCode, out var reqGroupCode)
                            && reqGroupCode != null
                            && approvalGroupMap.TryGetValue(reqGroupCode, out var approverId)
                            && approverId.HasValue
                            && approverNames.TryGetValue(approverId.Value, out var dApproverName)
                            ? dApproverName : "-",
                        can_approve = canApprove,
                        is_return_late = isReturnLate,
                        is_completed = isCompleted,
                        is_overdue = isOverdue,
                        is_ongoing = isOngoing,
                        is_future = isFuture
                    };
                }).ToList();

                return Ok(new
                {
                    success = true,
                    data,
                    totalCount = result.TotalCount,
                    page,
                    pageSize,
                    totalPages = result.TotalPages,
                    sortCol,
                    sortDir
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "An error occurred while processing your request." });
            }
        }

        #endregion

        #region Email Action Endpoints

        [HttpGet("approve")]
        public IActionResult ApproveBooking(int id)
        {
            return ProcessBookingAction(id, "approve");
        }

        [HttpGet("reject")]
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

                if (booking.car_booking_request_status != booking_request_status_type.pending)
                {
                    return Content(GenerateHtmlResponse(
                        "Already Processed",
                        $"This booking has already been {booking.car_booking_request_status}.",
                        "warning"
                    ), "text/html");
                }

                var newStatus = action == "approve"
                    ? booking_request_status_type.approved
                    : booking_request_status_type.rejected;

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
                booking.car_booking_approved_on = DateTimeHelper.NowUnspecified;
                booking.modified_date = DateTimeHelper.NowUnspecified;
                booking.modified_by = approverName;

                _s1context.SaveChanges();

                if (newStatus == booking_request_status_type.approved)
                {
                    SendApprovalNotification(booking);
                }

                var actionText = action == "approve" ? "Approved" : "Rejected";
                return Content(GenerateHtmlResponse(
                    $"{actionText} | Car Booking",
                    $"{booking.car_booking_title}",
                    "success"
                ), "text/html");
            }
            catch (Exception)
            {
                return Content(GenerateHtmlResponse(
                    "Error",
                    "An error occurred while processing your request.",
                    "error"
                ), "text/html");
            }
        }

        private void SendApprovalNotification(TrnCarBookingModel booking)
        {
            try
            {
                var emails = _s1context.MasAuthorize
                    .Where(a => a.email_group == EmailGroups.GeneralAdmin && a.is_active == true && !string.IsNullOrEmpty(a.email))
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
                        <strong>From:</strong> {booking.car_booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                        <strong>To:</strong> {booking.car_booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br><br>
                        Please ensure to return the car on time.
                    ";

                    var toEmail = emails.First();
                    var ccEmails = emails.Skip(1).ToList();
                    var cc = ccEmails.Any() ? string.Join(",", ccEmails) : "";

                    SendEmail("General Administration Team", toEmail!, cc, subject, content, "Car Booking System");
                }
            }
            catch (Exception ex)
            {
                writeEventLog($"Failed to send approval notification: {ex.Message}");
            }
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

        #endregion
    }
}
