using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models;
using SCS_Portal.Models.MeetingRoomBooking;
using SCS_Portal.Models.Enums;
using System.Data;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers
{
    public class MeetingRoomBookingController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IMeetingRoomBookingService _meetingRoomBookingService;

        public MeetingRoomBookingController(
            ApplicationDBContext tigercontext,
            S1DigitalizeDBContext s1context,
            IConfiguration config,
            IMeetingRoomBookingService meetingRoomBookingService)
            : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _s1context = s1context;
            _config = config;
            _meetingRoomBookingService = meetingRoomBookingService;
        }

        [GAOnly]
        public IActionResult ManageRooms()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageRooms = "active";

            var rooms = _s1context.MasMeetingRoom.ToList();
            return View(rooms);
        }

        [GAOnly]
        public IActionResult ManageEquipments()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageEquipments = "active";

            var equipments = _s1context.MasEquipment.ToList();
            ViewBag.Rooms = _s1context.MasMeetingRoom.ToList();
            return View(equipments);
        }

        [GAOnly]
        public IActionResult ManageApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageApproval = "active";

            return View();
        }

        public IActionResult RoomBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.roomBooking = "active";

            var bookings = _s1context.TrnBooking.ToList();
            ViewBag.Booking = _s1context.MasMeetingRoom
                .Where(b => b.meeting_room_isactive == true)
                .ToList();

            // Get employee names from ApplicationDBContext using PersonCode
            var empCodes = bookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var employees = _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && empCodes.Contains(p.PersonCode))
                .Select(p => new
                {
                    PersonCode = p.PersonCode,
                    FullName = (p.FnameE + " " + p.LnameE).Trim()
                })
                .ToList();

            ViewBag.Employees = employees.ToDictionary(e => int.Parse(e.PersonCode!), e => e.FullName);

            return View(bookings);
        }

        public IActionResult MyBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.IndexPersonnal = "active";
            ViewBag.myBooking = "active";

            var employee_id_str = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                return RedirectToAction("Login", "Home");
            }

            ViewBag.EmployeeId = employee_id;

            return View();
        }

        [HttpGet]
        public IActionResult GetEquipmentByRoom(int roomId)
        {
            try
            {
                var equipment = _s1context.MasEquipment
                    .Where(e => e.meeting_room_id == roomId)
                    .Select(e => new
                    {
                        equipment_id = e.equipment_id,
                        equipment_name = e.equipment_name,
                        quantity = e.quantity,
                        remark = e.remark
                    })
                    .ToList();

                return Json(new { success = true, data = equipment });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRoom(CreateRoomRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _meetingRoomBookingService.CreateRoomAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRoom(UpdateRoomRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _meetingRoomBookingService.UpdateRoomAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRoom(int meeting_room_id)
        {
            try
            {
                var  result = await _meetingRoomBookingService.DeleteRoomAsync(meeting_room_id);

                if (!result)
                {
                    return Json(new { success = false, message = "Room not found" });
                }

                return Json(new { success = true, message = "Room deleted successfully" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new {
                    success = false,
                    message = $"{ex.Message} | Inner: {innerMessage}"
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEquipment(CreateEquipmentRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _meetingRoomBookingService.CreateEquipmentAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = $"{ex.Message} | Inner: {innerMessage}" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEquipment(UpdateEquipmentRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _meetingRoomBookingService.UpdateEquipmentAsync(request, employee_id);

                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new
                {
                    success = false,
                    message = $"{ex.Message} | Inner: {innerMessage}"
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEquipment(int equipment_id)
        {
            try
            {
                var result = await _meetingRoomBookingService.DeleteEquipment(equipment_id);

                if (!result)
                {
                    return Json(new { success = false, message = "Equipment not found" });
                }

                return Json(new { success = true, message = "Equipment deleted successfully" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new {
                    success = false,
                    message = $"{ex.Message} | Inner: {innerMessage}"
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBooking(CreateBookingRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var result = await _meetingRoomBookingService.CreateBookingAsync(request, employee_id, baseUrl);

                if (!result.success)
                {
                    return Json(new { success = false, message = result.message });
                }

                // Send email if emailData is returned
                if (result.emailData != null)
                {
                    try
                    {
                        SendEmail(
                            "GA Team",
                            result.emailData.ToEmail,
                            result.emailData.CcEmails,
                            result.emailData.Subject,
                            result.emailData.Content,
                            "Meeting Room Booking System"
                        );
                    }
                    catch (Exception emailEx)
                    {
                        writeEventLog($"Failed to send email: {emailEx.Message}");
                    }
                }

                return Json(new { success = true, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new
                {
                    success = false,
                    message = $"{ex.Message} | Inner: {innerMessage}"
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBooking(UpdateBookingRequest request)
        {
            try
            {
                var employee_id_str = HttpContext.Session.GetString(SessionKeys.EmployeeId);

                if (string.IsNullOrEmpty(employee_id_str))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _meetingRoomBookingService.UpdateBookingAsync(request, employee_id_str);

                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new {
                    success = false,
                    message = $"{ex.Message} | Inner: {innerMessage}"
                });
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateBookingStatus(int booking_id, string status)
        {
            try
            {
                var employee_id_str = HttpContext.Session.GetString(SessionKeys.EmployeeId);

                if (string.IsNullOrEmpty(employee_id_str))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _meetingRoomBookingService.UpdateBookingStatusAsync(booking_id, status, employee_id_str);

                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new
                {
                    success = false,
                    message = $"{ex.Message} | Inner: {innerMessage}"
                });
            }
        }

    }
}
