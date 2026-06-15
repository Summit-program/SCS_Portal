using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.MeetingRoomBooking;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/room-booking")]
    [ApiController]
    public class MeetingRoomApiController : BaseController
    {
        private readonly IDataTableService _dataTableService;

        public MeetingRoomApiController(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IConfiguration config,
            IDataTableService dataTableService)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
        }

        [HttpGet("datatable")]
        public IActionResult GetBookings(
            string status = "pending",
            int page = 1,
            int pageSize = 10,
            string sortCol = "booking_id",
            string sortDir = "desc",
            int? empId = null,
            string? search = null)
        {
            try
            {
                if (!Enum.TryParse<booking_request_status_type>(status, true, out var statusType))
                {
                    return BadRequest(new { success = false, message = "Invalid status" });
                }

                var query = _s1context.TrnBooking.AsNoTracking()
                    .Where(b => b.booking_request_status == statusType);

                if (empId.HasValue)
                    query = query.Where(b => b.emp_id == empId.Value);

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var matchingRoomIds = _s1context.MasMeetingRoom
                        .Where(r => r.meeting_room_name.Contains(search) || (r.meeting_room_shortname != null && r.meeting_room_shortname.Contains(search)))
                        .Select(r => r.meeting_room_id)
                        .ToList();

                    var matchingEmpIds = _tigercontext.PNT_Person
                        .Where(p => p.PersonCode != null &&
                            ((p.FnameE + " " + p.LnameE).Contains(search) ||
                             (p.FnameT + " " + p.LnameT).Contains(search)))
                        .Select(p => p.PersonCode)
                        .ToList()
                        .Select(code => int.TryParse(code, out var id) ? id : 0)
                        .Where(id => id > 0)
                        .ToList();

                    query = query.Where(b =>
                        b.booking_title.Contains(search) ||
                        matchingRoomIds.Contains(b.meeting_room_id) ||
                        matchingEmpIds.Contains(b.emp_id));
                }

                var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);
                var bookings = result.Data;

                var roomIds = bookings.Select(b => b.meeting_room_id).Distinct().ToList();
                var rooms = _s1context.MasMeetingRoom
                    .Where(r => roomIds.Contains(r.meeting_room_id))
                    .ToDictionary(r => r.meeting_room_id, r => r.meeting_room_name);

                var empCodes = bookings
                    .Select(b => b.emp_id.ToString())
                    .Union(bookings.Where(b => b.booking_approved_by.HasValue).Select(b => b.booking_approved_by!.Value.ToString()))
                    .Distinct()
                    .ToList();
                var employees = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode != null && p.ResignStatus == true && p.ChkDeletePerson == true && empCodes.Contains(p.PersonCode))
                    .AsEnumerable()
                    .Where(p => int.TryParse(p.PersonCode, out _))
                    .GroupBy(p => int.Parse(p.PersonCode!))
                    .ToDictionary(g => g.Key, g => (g.First().FnameE + " " + g.First().LnameE).Trim());

                var data = bookings.Select(b => new
                {
                    booking_id = b.booking_id,
                    booking_title = b.booking_title,
                    room_name = rooms.GetValueOrDefault(b.meeting_room_id, "N/A"),
                    booking_from = b.booking_from.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    booking_from_raw = b.booking_from,
                    booking_to = b.booking_to.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    booking_to_raw = b.booking_to,
                    booking_visitor_group = b.booking_visitor_group.ToString(),
                    booking_participant_number = b.booking_participant_number,
                    emp_id = b.emp_id,
                    emp_name = employees.GetValueOrDefault(b.emp_id) ?? b.created_by ?? "Unknown",
                    booking_approved_by = b.booking_approved_by,
                    approver_name = b.booking_approved_by.HasValue && employees.ContainsKey(b.booking_approved_by.Value)
                        ? employees[b.booking_approved_by.Value]
                        : "Unknown",
                    booking_approved_on = b.booking_approved_on?.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    booking_reason = b.booking_reason,
                    can_cancel = b.booking_from > DateTime.Now,
                    can_edit = b.booking_to > DateTime.Now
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

    }
}
