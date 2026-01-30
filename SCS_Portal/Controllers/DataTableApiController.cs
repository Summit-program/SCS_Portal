using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.MeetingRoomBooking;
using System.Linq;
using System.Linq.Expressions;

namespace SCS_Portal.Controllers
{
    [Route("api/datatable")]
    [ApiController]
    public class DataTableApiController : ControllerBase
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private static bool? _useLegacyPagination = null;

        public DataTableApiController(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        /// <summary>
        /// Apply pagination compatible with both old and new SQL Server versions
        /// </summary>
        private List<T> ApplyPagination<T>(IQueryable<T> query, int page, int pageSize) where T : class
        {
            // Check SQL Server version only once
            if (_useLegacyPagination == null)
            {
                try
                {
                    var versionQuery = _s1context.Database.SqlQueryRaw<string>(
                        "SELECT CAST(SERVERPROPERTY('ProductVersion') AS NVARCHAR(128)) AS Value");
                    var serverVersion = versionQuery.FirstOrDefault();

                    if (serverVersion != null)
                    {
                        var majorVersion = int.Parse(serverVersion.Split('.')[0]);
                        // SQL Server 2012 = version 11, supports OFFSET-FETCH
                        _useLegacyPagination = majorVersion < 11;
                    }
                    else
                    {
                        _useLegacyPagination = true; // Default to legacy if version check fails
                    }
                }
                catch
                {
                    _useLegacyPagination = true; // Default to legacy on error
                }
            }

            if (_useLegacyPagination == true)
            {
                // SQL Server 2008 or earlier - load to memory then paginate
                return query.ToList()
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }
            else
            {
                // SQL Server 2012+ - use standard OFFSET-FETCH
                return query
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }
        }

        /// <summary>
        /// Generic endpoint for server-side datatable operations (sorting, pagination)
        /// </summary>
        [HttpGet("bookings")]
        public IActionResult GetBookings(
            string status = "pending",
            int page = 1,
            int pageSize = 10,
            string sortCol = "booking_id",
            string sortDir = "desc",
            int? empId = null)
        {
            try
            {
                // Parse status
                if (!Enum.TryParse<booking_request_status_type>(status, true, out var statusType))
                {
                    return BadRequest(new { success = false, message = "Invalid status" });
                }

                // Base query
                var query = _s1context.TrnBooking.AsNoTracking()
                    .Where(b => b.booking_request_status == statusType);

                // Filter by employee if provided (for "My Bookings" pages)
                if (empId.HasValue)
                {
                    query = query.Where(b => b.emp_id == empId.Value);
                }

                // Get total count before pagination
                var totalCount = query.Count();

                // Apply sorting
                query = ApplyBookingSorting(query, sortCol, sortDir);

                // Apply pagination (compatible with old SQL Server)
                var bookings = ApplyPagination(query, page, pageSize);

                // Get room names
                var roomIds = bookings.Select(b => b.meeting_room_id).Distinct().ToList();
                var rooms = _s1context.MasMeetingRoom
                    .Where(r => roomIds.Contains(r.meeting_room_id))
                    .ToDictionary(r => r.meeting_room_id, r => r.meeting_room_name);

                // Get employee names - include both requester and approver
                var empCodes = bookings
                    .Select(b => b.emp_id.ToString())
                    .Union(bookings.Where(b => b.booking_approved_by.HasValue).Select(b => b.booking_approved_by!.Value.ToString()))
                    .Distinct()
                    .ToList();
                var employees = _tigercontext.PNT_Person
                    .Where(p => empCodes.Contains(p.PersonCode))
                    .ToDictionary(p => int.Parse(p.PersonCode), p => (p.FnameE + " " + p.LnameE).Trim());

                // Map to response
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
                    emp_name = employees.GetValueOrDefault(b.emp_id, "Unknown"),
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
                    totalCount,
                    page,
                    pageSize,
                    totalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                    sortCol,
                    sortDir
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Generic endpoint for car bookings
        /// </summary>
        [HttpGet("car-bookings")]
        public IActionResult GetCarBookings(
        string status = "pending",
        int page = 1,
        int pageSize = 10,
        string sortCol = "car_booking_id",
        string sortDir = "desc",
        int? empId = null,
        bool filterByApprover = false) // ← Add this parameter
        {
            try
            {
                // Parse status
                if (!Enum.TryParse<booking_request_status_type>(status, true, out var statusType))
                {
                    return BadRequest(new { success = false, message = "Invalid status" });
                }

                var currentUserEmpId = HttpContext.Session.GetString("employee_id");
                decimal? currentUserPersonId = null;

                if (!string.IsNullOrEmpty(currentUserEmpId))
                {
                    currentUserPersonId = _tigercontext.PNT_Person
                        .Where(p => p.PersonCode == currentUserEmpId)
                        .Select(p => p.PersonID)
                        .FirstOrDefault();
                }

                // Base query
                var query = _s1context.TrnCarBooking.AsNoTracking()
                    .Where(b => b.car_booking_request_status == statusType);

                // Filter by employee if provided (for "My Bookings")
                if (empId.HasValue)
                {
                    query = query.Where(b => b.emp_id == empId.Value);
                }

                // Filter by approver's group (for non-admin approvers)
                if (filterByApprover)
                {
                    var approverEmpId = HttpContext.Session.GetString("employee_id");
                    if (!string.IsNullOrEmpty(approverEmpId))
                    {
                        var approverPerson = _tigercontext.PNT_Person
                            .FirstOrDefault(p => p.PersonCode == approverEmpId);

                        if (approverPerson != null && int.TryParse(approverEmpId, out int currentEmpId))
                        {
                            var approverPersonId = approverPerson.PersonID;

                            // Find all approval groups where this user is the approver or requester
                            var approveGroups = _tigercontext.TAM_ApproveGroup
                                .Where(g => g.personid1 == approverPersonId)
                                .ToList();

                            // Get all employee IDs from groups this approver manages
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

                            // Filter bookings to only show employees this approver manages
                            query = query.Where(b => allGroupEmpIds.Contains(b.emp_id) || b.emp_id == currentEmpId);
                        }
                    }
                }

                // Get total count
                var totalCount = query.Count();

                // Apply sorting
                query = ApplyCarBookingSorting(query, sortCol, sortDir);

                // Apply pagination (compatible with old SQL Server)
                var bookings = ApplyPagination(query, page, pageSize);

                // Get car info
                var carIds = bookings.Select(b => b.car_id).Distinct().ToList();
                var cars = _s1context.MasCar
                    .Where(c => carIds.Contains(c.car_id))
                    .ToDictionary(c => c.car_id, c => new { c.car_make, c.car_model, c.car_license_plate });

                // Get employee names - include both requester and approver
                var empCodes = bookings
                    .Select(b => b.emp_id.ToString())
                    .Union(bookings.Where(b => b.car_booking_approved_by.HasValue).Select(b => b.car_booking_approved_by!.Value.ToString()))
                    .Distinct()
                    .ToList();
                var employees = _tigercontext.PNT_Person
                    .Where(p => empCodes.Contains(p.PersonCode))
                    .ToDictionary(p => int.Parse(p.PersonCode), p => new {
                        Name = (p.FnameE + " " + p.LnameE).Trim(),
                        GroupCode = p.GroupCode
                    });

                // Get approval groups for current user to check if they can approve each booking
                Dictionary<int?, bool> canApproveMap = new Dictionary<int?, bool>();

                if (currentUserPersonId.HasValue)
                {
                    var approveGroups = _tigercontext.TAM_ApproveGroup
                        .Where(g => g.personid1 == currentUserPersonId.Value)
                        .ToList();

                    // Get all GroupIDs this approver can approve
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

                // Build designated approver map: requester GroupCode -> approver name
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

                // Map to response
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
                        emp_name = employees.GetValueOrDefault(b.emp_id)?.Name ?? "Unknown",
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
                            && approvalGroupMap.TryGetValue(reqGroupCode, out var approverId)
                            && approverNames.TryGetValue(approverId, out var dApproverName)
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
                    totalCount,
                    page,
                    pageSize,
                    totalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                    sortCol,
                    sortDir
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        private IQueryable<TrnBookingModel> ApplyBookingSorting(IQueryable<TrnBookingModel> query, string sortCol, string sortDir)
        {
            bool isAsc = sortDir?.ToLower() == "asc";

            return sortCol?.ToLower() switch
            {
                "booking_id" or "id" => isAsc ? query.OrderBy(b => b.booking_id) : query.OrderByDescending(b => b.booking_id),
                "booking_title" or "title" => isAsc ? query.OrderBy(b => b.booking_title) : query.OrderByDescending(b => b.booking_title),
                "booking_from" or "from" => isAsc ? query.OrderBy(b => b.booking_from) : query.OrderByDescending(b => b.booking_from),
                "booking_to" or "to" => isAsc ? query.OrderBy(b => b.booking_to) : query.OrderByDescending(b => b.booking_to),
                "booking_approved_on" or "approved_on" or "approved_date" => isAsc ? query.OrderBy(b => b.booking_approved_on) : query.OrderByDescending(b => b.booking_approved_on),
                "emp_id" => isAsc ? query.OrderBy(b => b.emp_id) : query.OrderByDescending(b => b.emp_id),
                _ => query.OrderByDescending(b => b.booking_id)
            };
        }

        private IQueryable<TrnCarBookingModel> ApplyCarBookingSorting(IQueryable<TrnCarBookingModel> query, string sortCol, string sortDir)
        {
            bool isAsc = sortDir?.ToLower() == "asc";

            return sortCol?.ToLower() switch
            {
                "car_booking_id" or "id" => isAsc ? query.OrderBy(b => b.car_booking_id) : query.OrderByDescending(b => b.car_booking_id),
                "car_booking_title" or "title" => isAsc ? query.OrderBy(b => b.car_booking_title) : query.OrderByDescending(b => b.car_booking_title),
                "car_booking_from" or "from" => isAsc ? query.OrderBy(b => b.car_booking_from) : query.OrderByDescending(b => b.car_booking_from),
                "car_booking_to" or "to" => isAsc ? query.OrderBy(b => b.car_booking_to) : query.OrderByDescending(b => b.car_booking_to),
                "car_booking_approved_on" or "approved_on" or "approved_date" => isAsc ? query.OrderBy(b => b.car_booking_approved_on) : query.OrderByDescending(b => b.car_booking_approved_on),
                "emp_id" => isAsc ? query.OrderBy(b => b.emp_id) : query.OrderByDescending(b => b.emp_id),
                _ => query.OrderByDescending(b => b.car_booking_id)
            };
        }
    }
}