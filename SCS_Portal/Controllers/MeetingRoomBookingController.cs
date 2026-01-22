using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;
using System.Data;
using System.Text.RegularExpressions;

namespace SCS_Portal.Controllers
{
    public class MeetingRoomBookingController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;

        public MeetingRoomBookingController(ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, IConfiguration config) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _s1context = s1context;
            _config = config;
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
        public IActionResult ManageApproval(
            int pendingPage = 1,
            int approvedPage = 1,
            int rejectedPage = 1,
            int canceledPage = 1,
            int pendingPageSize = 10,
            int approvedPageSize = 10,
            int rejectedPageSize = 10,
            int canceledPageSize = 10)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageApproval = "active";

            var statusCounts = _s1context.TrnBooking
                .GroupBy(b => b.booking_request_status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToList()
                .ToDictionary(x => x.Status, x => x.Count);

            var totalPending = statusCounts.GetValueOrDefault(booking_request_status_type.pending, 0);
            var totalApproved = statusCounts.GetValueOrDefault(booking_request_status_type.approved, 0);
            var totalRejected = statusCounts.GetValueOrDefault(booking_request_status_type.rejected, 0);
            var totalCanceled = statusCounts.GetValueOrDefault(booking_request_status_type.canceled, 0);

            // ✅ Fetch paginated data (4 queries)
            var pendingBookings = _s1context.TrnBooking
                .Where(b => b.booking_request_status == booking_request_status_type.pending)
                .OrderByDescending(b => b.booking_id)
                .Skip((pendingPage - 1) * pendingPageSize)
                .Take(pendingPageSize)
                .ToList();

            var approvedBookings = _s1context.TrnBooking
                .Where(b => b.booking_request_status == booking_request_status_type.approved)
                .OrderByDescending(b => b.booking_id)
                .Skip((approvedPage - 1) * approvedPageSize)
                .Take(approvedPageSize)
                .ToList();

            var rejectedBookings = _s1context.TrnBooking
                .Where(b => b.booking_request_status == booking_request_status_type.rejected)
                .OrderByDescending(b => b.booking_id)
                .Skip((rejectedPage - 1) * rejectedPageSize)
                .Take(rejectedPageSize)
                .ToList();

            var canceledBookings = _s1context.TrnBooking
                .Where(b => b.booking_request_status == booking_request_status_type.canceled)
                .OrderByDescending(b => b.booking_id)
                .Skip((canceledPage - 1) * canceledPageSize)
                .Take(canceledPageSize)
                .ToList();

            // Store bookings by status
            ViewBag.PendingBookings = pendingBookings;
            ViewBag.ApprovedBookings = approvedBookings;
            ViewBag.RejectedBookings = rejectedBookings;
            ViewBag.CanceledBookings = canceledBookings;

            // Store totals
            ViewBag.TotalPending = totalPending;
            ViewBag.TotalApproved = totalApproved;
            ViewBag.TotalRejected = totalRejected;
            ViewBag.TotalCanceled = totalCanceled;

            // Store page numbers
            ViewBag.PendingPage = pendingPage;
            ViewBag.ApprovedPage = approvedPage;
            ViewBag.RejectedPage = rejectedPage;
            ViewBag.CanceledPage = canceledPage;

            // Store page sizes
            ViewBag.PendingPageSize = pendingPageSize;
            ViewBag.ApprovedPageSize = approvedPageSize;
            ViewBag.RejectedPageSize = rejectedPageSize;
            ViewBag.CanceledPageSize = canceledPageSize;

            // Get all bookings for related data
            var allBookings = pendingBookings
                .Concat(approvedBookings)
                .Concat(rejectedBookings)
                .Concat(canceledBookings)
                .ToList();

            // Get meeting rooms
            ViewBag.Booking = _s1context.MasMeetingRoom.ToList();

            // Get employee names
            var empCodes = allBookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var employees = _tigercontext.PNT_Person
                .Where(p => empCodes.Contains(p.PersonCode))
                .ToDictionary(p => int.Parse(p.PersonCode), p => p.FnameE + " " + p.LnameE);

            ViewBag.Employees = employees;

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
                .Where(p => empCodes.Contains(p.PersonCode))
                .Select(p => new
                {
                    PersonCode = p.PersonCode,
                    FullName = (p.FnameE + " " + p.LnameE).Trim()
                })
                .ToList();

            ViewBag.Employees = employees.ToDictionary(e => int.Parse(e.PersonCode), e => e.FullName);

            return View(bookings);
        }

        public IActionResult MyBooking(
            int pendingPage = 1,
            int approvedPage = 1,
            int rejectedPage = 1,
            int canceledPage = 1,
            int pendingPageSize = 10,
            int approvedPageSize = 10,
            int rejectedPageSize = 10,
            int canceledPageSize = 10)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.IndexPersonnal = "active";
            ViewBag.myBooking = "active";

            var employee_id_str = HttpContext.Session.GetString("employee_id");
            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                return RedirectToAction("Login", "Home");
            }

            var statusCounts = _s1context.TrnBooking
                .Where(b => b.emp_id == employee_id)
                .GroupBy(b => b.booking_request_status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToList()
                .ToDictionary(x => x.Status, x => x.Count);

            var totalPending = statusCounts.GetValueOrDefault(booking_request_status_type.pending, 0);
            var totalApproved = statusCounts.GetValueOrDefault(booking_request_status_type.approved, 0);
            var totalRejected = statusCounts.GetValueOrDefault(booking_request_status_type.rejected, 0);
            var totalCanceled = statusCounts.GetValueOrDefault(booking_request_status_type.canceled, 0);

            var pendingBookings = _s1context.TrnBooking
                .Where(b => b.emp_id == employee_id &&
                            b.booking_request_status == booking_request_status_type.pending)
                .OrderByDescending(b => b.booking_id)
                .Skip((pendingPage - 1) * pendingPageSize)
                .Take(pendingPageSize)
                .ToList();

            var approvedBookings = _s1context.TrnBooking
                .Where(b => b.emp_id == employee_id &&
                            b.booking_request_status == booking_request_status_type.approved)
                .OrderByDescending(b => b.booking_id)
                .Skip((approvedPage - 1) * approvedPageSize)
                .Take(approvedPageSize)
                .ToList();

            var rejectedBookings = _s1context.TrnBooking
                .Where(b => b.emp_id == employee_id &&
                            b.booking_request_status == booking_request_status_type.rejected)
                .OrderByDescending(b => b.booking_id)
                .Skip((rejectedPage - 1) * rejectedPageSize)
                .Take(rejectedPageSize)
                .ToList();

            var canceledBookings = _s1context.TrnBooking
                .Where(b => b.emp_id == employee_id &&
                            b.booking_request_status == booking_request_status_type.canceled)
                .OrderByDescending(b => b.booking_id)
                .Skip((canceledPage - 1) * canceledPageSize)
                .Take(canceledPageSize)
                .ToList();

            // Store bookings by status
            ViewBag.PendingBookings = pendingBookings;
            ViewBag.ApprovedBookings = approvedBookings;
            ViewBag.RejectedBookings = rejectedBookings;
            ViewBag.CanceledBookings = canceledBookings;

            // Store totals
            ViewBag.TotalPending = totalPending;
            ViewBag.TotalApproved = totalApproved;
            ViewBag.TotalRejected = totalRejected;
            ViewBag.TotalCanceled = totalCanceled;

            // Store page numbers
            ViewBag.PendingPage = pendingPage;
            ViewBag.ApprovedPage = approvedPage;
            ViewBag.RejectedPage = rejectedPage;
            ViewBag.CanceledPage = canceledPage;

            // Store page sizes
            ViewBag.PendingPageSize = pendingPageSize;
            ViewBag.ApprovedPageSize = approvedPageSize;
            ViewBag.RejectedPageSize = rejectedPageSize;
            ViewBag.CanceledPageSize = canceledPageSize;

            var allBookings = pendingBookings
                .Concat(approvedBookings)
                .Concat(rejectedBookings)
                .Concat(canceledBookings)
                .ToList();

            var roomIds = allBookings.Select(b => b.meeting_room_id).Distinct().ToList();
            var rooms = _s1context.MasMeetingRoom
                .Where(m => roomIds.Contains(m.meeting_room_id))
                .ToList();

            ViewBag.Booking = rooms;

            var employees = _tigercontext.PNT_Person
                .Where(e => e.PersonCode == employee_id_str)
                .ToList();

            ViewBag.Employees = employees
                .Where(e => !string.IsNullOrEmpty(e.PersonCode) && int.TryParse(e.PersonCode, out _))
                .ToDictionary(e => int.Parse(e.PersonCode), e => e.FnameE + " " + e.LnameE);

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
        public IActionResult CreateRoom(string meeting_room_name, string? meeting_room_shortname, string meeting_room_location, int meeting_room_capacity, bool meeting_room_isactive,
            IFormFile? meeting_room_image, IFormFile? meeting_room_image2, IFormFile? meeting_room_image3, IFormFile? meeting_room_image4, IFormFile? meeting_room_image5)
        {
            try
            {
                // Create model manually
                var model = new MasMeetingRoomModel
                {
                    meeting_room_name = meeting_room_name,
                    meeting_room_shortname = meeting_room_shortname,
                    meeting_room_capacity = meeting_room_capacity,
                    meeting_room_isactive = meeting_room_isactive
                };

                // Parse location enum from string
                if (Enum.TryParse<meeting_room_location_type>(meeting_room_location, true, out var locationEnum))
                {
                    model.meeting_room_location = locationEnum;
                }
                else
                {
                    return Json(new { success = false, message = $"Invalid location value: '{meeting_room_location}'" });
                }

                // Create directory if it doesn't exist
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "MeetingRoomImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                // Handle all 5 image uploads
                var images = new[] { meeting_room_image, meeting_room_image2, meeting_room_image3, meeting_room_image4, meeting_room_image5 };
                var imageProperties = new[] { "meeting_room_image", "meeting_room_image2", "meeting_room_image3", "meeting_room_image4", "meeting_room_image5" };

                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i] != null && images[i].Length > 0)
                    {
                        // Generate unique filename
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(images[i].FileName);
                        var filePath = Path.Combine(uploadPath, fileName);

                        // Save file
                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            images[i].CopyTo(stream);
                        }

                        // Store relative path in model using reflection
                        var relativePath = $"Images/MeetingRoomImages/{fileName}";
                        var property = model.GetType().GetProperty(imageProperties[i]);
                        property?.SetValue(model, relativePath);
                    }
                }

                // Set audit fields
                var employee_id = HttpContext.Session.GetString("employee_id");
                var creator = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id);
                model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
                model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                model.modified_by = null;
                model.modified_date = null;

                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = "Invalid data: " + string.Join(", ", errors) });
                }

                _s1context.MasMeetingRoom.Add(model);
                _s1context.SaveChanges();

                return Json(new { success = true, message = "Room created successfully" });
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
        public IActionResult UpdateRoom(int meeting_room_id, string meeting_room_name, string? meeting_room_shortname,string meeting_room_location, int meeting_room_capacity, bool meeting_room_isactive,
            IFormFile? meeting_room_image, IFormFile? meeting_room_image2, IFormFile? meeting_room_image3, IFormFile? meeting_room_image4, IFormFile? meeting_room_image5)
        {
            try
            {
                var room = _s1context.MasMeetingRoom.Find(meeting_room_id);
                if (room == null)
                {
                    return Json(new { success = false, message = "Room not found" });
                }

                // Update basic fields
                room.meeting_room_name = meeting_room_name;
                room.meeting_room_shortname = meeting_room_shortname;
                room.meeting_room_capacity = meeting_room_capacity;
                room.meeting_room_isactive = meeting_room_isactive;

                // Parse location enum from string
                if (Enum.TryParse<meeting_room_location_type>(meeting_room_location, true, out var locationEnum))
                {
                    room.meeting_room_location = locationEnum;
                }
                else
                {
                    return Json(new { success = false, message = $"Invalid location value: '{meeting_room_location}'" });
                }

                // Create directory if it doesn't exist
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "MeetingRoomImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                // Handle all 5 image uploads
                var images = new[] { meeting_room_image, meeting_room_image2, meeting_room_image3, meeting_room_image4, meeting_room_image5 };
                var imageProperties = new[] { "meeting_room_image", "meeting_room_image2", "meeting_room_image3", "meeting_room_image4", "meeting_room_image5" };

                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i] != null && images[i].Length > 0)
                    {
                        // Get current image path from model
                        var property = room.GetType().GetProperty(imageProperties[i]);
                        var currentImagePath = property?.GetValue(room) as string;

                        // Delete old image if exists
                        if (!string.IsNullOrEmpty(currentImagePath))
                        {
                            var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", currentImagePath.TrimStart('/'));
                            if (System.IO.File.Exists(oldImagePath))
                            {
                                System.IO.File.Delete(oldImagePath);
                            }
                        }

                        // Generate unique filename
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(images[i].FileName);
                        var filePath = Path.Combine(uploadPath, fileName);

                        // Save file
                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            images[i].CopyTo(stream);
                        }

                        // Store relative path in model using reflection
                        var relativePath = $"Images/MeetingRoomImages/{fileName}";
                        property?.SetValue(room, relativePath);
                    }
                }

                // Set audit fields
                var employee_id = HttpContext.Session.GetString("employee_id");
                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id);
                room.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
                room.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _s1context.SaveChanges();

                return Json(new { success = true, message = "Room updated successfully" });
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
        public IActionResult DeleteRoom(int meeting_room_id)
        {
            try
            {
                var room = _s1context.MasMeetingRoom.Find(meeting_room_id);
                if (room == null)
                {
                    return Json(new { success = false, message = "Room not found" });
                }

                // Delete all associated images if they exist
                var imageProperties = new[] { "meeting_room_image", "meeting_room_image2", "meeting_room_image3", "meeting_room_image4", "meeting_room_image5" };

                foreach (var propertyName in imageProperties)
                {
                    var property = room.GetType().GetProperty(propertyName);
                    var imagePath = property?.GetValue(room) as string;

                    if (!string.IsNullOrEmpty(imagePath))
                    {
                        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                        if (System.IO.File.Exists(fullPath))
                        {
                            System.IO.File.Delete(fullPath);
                        }
                    }
                }

                // Delete room from database
                _s1context.MasMeetingRoom.Remove(room);
                _s1context.SaveChanges();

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
        public IActionResult CreateEquipment(int meeting_room_id, string equipment_name, int? quantity, string? remark, IFormFile? equipment_image)
        {
            try
            {
                var model = new MasEquipmentModel
                {
                    meeting_room_id = meeting_room_id,
                    equipment_name = equipment_name,
                    quantity = quantity,
                    remark = remark
                };

                // Handle image upload
                if (equipment_image != null && equipment_image.Length > 0)
                {
                    // Create directory if it doesn't exist
                    var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "EquipmentImages");
                    if (!Directory.Exists(uploadPath))
                    {
                        Directory.CreateDirectory(uploadPath);
                    }

                    // Generate unique filename
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(equipment_image.FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    // Save file
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        equipment_image.CopyTo(stream);
                    }

                    // Store relative path in model
                    model.equipment_image = $"Images/EquipmentImages/{fileName}";
                }

                // Set audit fields
                var employee_id = HttpContext.Session.GetString("employee_id");
                var creator = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id);
                model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
                model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                model.modified_by = null;
                model.modified_date = null;

                _s1context.MasEquipment.Add(model);
                _s1context.SaveChanges();

                return Json(new { success = true, message = "Equipment created successfully" });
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
        public IActionResult UpdateEquipment(int equipment_id, int meeting_room_id, string equipment_name, int? quantity, string? remark, IFormFile? equipment_image)
        {
            try
            {
                var equipment = _s1context.MasEquipment.Find(equipment_id);
                if (equipment == null)
                {
                    return Json(new { success = false, message = "Equipment not found" });
                }

                // Update fields
                equipment.meeting_room_id = meeting_room_id;
                equipment.equipment_name = equipment_name;
                equipment.quantity = quantity;
                equipment.remark = remark;

                // Handle image upload if new image provided
                if (equipment_image != null && equipment_image.Length > 0)
                {
                    // Delete old image if exists
                    if (!string.IsNullOrEmpty(equipment.equipment_image))
                    {
                        var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", equipment.equipment_image.TrimStart('/'));
                        if (System.IO.File.Exists(oldImagePath))
                        {
                            System.IO.File.Delete(oldImagePath);
                        }
                    }

                    // Create directory if it doesn't exist
                    var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "EquipmentImages");
                    if (!Directory.Exists(uploadPath))
                    {
                        Directory.CreateDirectory(uploadPath);
                    }

                    // Generate unique filename
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(equipment_image.FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    // Save file
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        equipment_image.CopyTo(stream);
                    }

                    // Store relative path in model
                    equipment.equipment_image = $"Images/EquipmentImages/{fileName}";
                }

                // Set audit fields
                var employee_id = HttpContext.Session.GetString("employee_id");
                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id);
                equipment.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
                equipment.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _s1context.SaveChanges();

                return Json(new { success = true, message = "Equipment updated successfully" });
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
        public IActionResult DeleteEquipment(int equipment_id)
        {
            try
            {
                var equipment = _s1context.MasEquipment.Find(equipment_id);
                if (equipment == null)
                {
                    return Json(new { success = false, message = "Equipment not found" });
                }

                // Delete associated image if exists
                if (!string.IsNullOrEmpty(equipment.equipment_image))
                {
                    var imagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", equipment.equipment_image.TrimStart('/'));
                    if (System.IO.File.Exists(imagePath))
                    {
                        System.IO.File.Delete(imagePath);
                    }
                }

                // Delete equipment from database
                _s1context.MasEquipment.Remove(equipment);
                _s1context.SaveChanges();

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
        public IActionResult CreateBooking(string booking_title, DateTime booking_from, DateTime booking_to, string? booking_reason, string booking_visitor_group, int booking_participant_number, int meeting_room_id)
        {
            try
            {
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                // Parse visitor group enum from string
                if (!Enum.TryParse<booking_visitor_group_type>(booking_visitor_group, true, out var visitorGroupEnum))
                {
                    return Json(new { success = false, message = $"Invalid visitor group value: '{booking_visitor_group}'" });
                }

                // Get employee ID from session
                var employee_id_str = HttpContext.Session.GetString("employee_id");
                if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int emp_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }


                // Check for time overlap with pending or approved bookings for the same room
                var overlappingBooking = _s1context.TrnBooking
                     .Where(b => b.meeting_room_id == meeting_room_id)
                     .Where(b => b.booking_request_status == booking_request_status_type.pending ||
                                 b.booking_request_status == booking_request_status_type.approved)
                     .Where(b => b.booking_from < booking_to && b.booking_to > booking_from)
                     .FirstOrDefault();

                if (overlappingBooking != null)
                {
                    return Json(new {
                        success = false,
                        message = $"This room is already booked from {overlappingBooking.booking_from.ToString("d MMM, HH:mm yyyy", culture)} to {overlappingBooking.booking_to.ToString("d MMM, HH:mm yyyy ", culture)}. Please choose a different time."
                    });
                }

                if (booking_from < DateTime.Now)
                {
                    return Json(new
                    {
                        success = false,
                        message = $"Booking cannot be made for past dates or times."
                    });
                }

                var model = new TrnBookingModel
                {
                    booking_title = booking_title,
                    booking_from = booking_from,
                    booking_to = booking_to,
                    booking_reason = booking_reason,
                    booking_request_status = booking_request_status_type.pending,
                    booking_visitor_group = visitorGroupEnum,
                    booking_participant_number = booking_participant_number,
                    emp_id = emp_id,
                    meeting_room_id = meeting_room_id,
                    booking_approved_by = null,
                    booking_approved_on = null
                };

                // Set audit fields
                var creator = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id_str);
                model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id_str;
                model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                model.modified_by = null;
                model.modified_date = null;

                _s1context.TrnBooking.Add(model);
                _s1context.SaveChanges();

                // Send email to all users in email_group when booking is created
                if (model.booking_request_status == booking_request_status_type.pending)
                {
                    try
                    {
                        // Get all emails from email_group = 'ga@scseira.com'
                        var emails = _s1context.Authorize
                            .Where(a => a.email_group == "ga@scseira.com" && a.is_active == true && !string.IsNullOrEmpty(a.email))
                            .Select(a => a.email)
                            .Distinct()
                            .ToList();

                        if (emails.Any())
                        {
                            // Get requester name
                            var requester = _tigercontext.PNT_Person
                                .FirstOrDefault(p => p.PersonCode == model.emp_id.ToString());
                            var requesterName = requester != null ? $"{requester.FnameE} {requester.LnameE}" : "User";

                            // Get room info
                            var room = _s1context.MasMeetingRoom.FirstOrDefault(m => m.meeting_room_id == model.meeting_room_id);
                            var roomName = room?.meeting_room_name ?? "N/A";
                            var location = room?.meeting_room_location;

                            var approvalUrl = $"{Request.Scheme}://{Request.Host}/MeetingRoomBooking/ManageApproval";

                            var subject = "Meeting Room Booking Request";
                            var content = $@"
                                Meeting room booking is <strong style='color:yellow;'>PENDING</strong>.<br><br>
                                <strong>Requester:</strong> {requesterName}<br>
                                <strong>Title:</strong> {model.booking_title}<br>
                                <strong>Room:</strong> {roomName} - {location}<br>
                                <strong>From:</strong> {model.booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                                <strong>To:</strong> {model.booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br><br>
                                <table cellspacing='0' cellpadding='0'>
                                    <tr>
                                        <td align='center' bgcolor='#007bff' style='border-radius: 5px;'>
                                            <a href='{approvalUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                                                View Request
                                            </a>
                                        </td>
                                    </tr>
                                </table>
                            ";

                            // First email as TO, rest as CC
                            var toEmail = emails.First();
                            var ccEmails = emails.Skip(1).ToList();
                            var cc = ccEmails.Any() ? string.Join(",", ccEmails) : "";

                            SendEmail("General Administration Team", toEmail!, cc, subject, content, "Meeting Room Booking System");
                        }
                    }
                    catch (Exception emailEx)
                    {
                        writeEventLog($"Failed to send approval email: {emailEx.Message}");
                    }
                }

                return Json(new { success = true, message = "Booking created successfully" });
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
        public IActionResult UpdateBooking(int booking_id, string booking_title, DateTime booking_from, DateTime booking_to, string? booking_reason, string booking_visitor_group, int booking_participant_number)
        {
            try
            {
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                var booking = _s1context.TrnBooking.Find(booking_id);
                if (booking == null)
                {
                    return Json(new { success = false, message = "Booking not found" });
                }

                // Parse visitor group enum from string
                if (!Enum.TryParse<booking_visitor_group_type>(booking_visitor_group, true, out var visitorGroupEnum))
                {
                    return Json(new { success = false, message = $"Invalid visitor group value: '{booking_visitor_group}'" });
                }

                // Validate booking_from is not in the past
                if (booking_from < DateTime.Now)
                {
                    return Json(new
                    {
                        success = false,
                        message = $"Booking cannot be made for past dates or times."
                    });
                }

                if (booking_to < DateTime.Now)
                {
                    return Json(new
                    {
                        success = false,
                        message = $"Booking cannot be updated. The booking has already ended."
                    });
                }

                // Check for time overlap with pending or approved bookings for the same room (excluding current booking)
                var overlappingBooking = _s1context.TrnBooking
                     .Where(b => b.meeting_room_id == booking.meeting_room_id)
                     .Where(b => b.booking_id != booking_id) // Exclude current booking
                     .Where(b => b.booking_request_status == booking_request_status_type.pending ||
                                 b.booking_request_status == booking_request_status_type.approved)
                     .Where(b => b.booking_from < booking_to && b.booking_to > booking_from)
                     .FirstOrDefault();

                if (overlappingBooking != null)
                {
                    return Json(new {
                        success = false,
                        message = $"This room is already booked from {overlappingBooking.booking_from.ToString("d MMM, HH:mm yyyy", culture)} to {overlappingBooking.booking_to.ToString("d MMM, HH:mm yyyy", culture)}. Please choose a different time."
                    });
                }

                // Update booking fields
                booking.booking_title = booking_title;
                booking.booking_from = booking_from;
                booking.booking_to = booking_to;
                booking.booking_reason = booking_reason;
                booking.booking_visitor_group = visitorGroupEnum;
                booking.booking_participant_number = booking_participant_number;

                // Set audit fields
                var employee_id_str = HttpContext.Session.GetString("employee_id");
                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id_str);
                booking.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id_str;
                booking.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _s1context.SaveChanges();

                return Json(new { success = true, message = "Booking updated successfully" });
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
        public IActionResult UpdateBookingStatus(int booking_id, string status)
        {
            try
            {
                var booking = _s1context.TrnBooking.Find(booking_id);
                if (booking == null)
                {
                    return Json(new { success = false, message = "Booking not found" });
                }

                if (!Enum.TryParse<booking_request_status_type>(status, out var newStatus))
                {
                    return Json(new { success = false, message = "Invalid status value" });
                }

                if (newStatus == booking_request_status_type.canceled && booking.booking_from <= DateTime.Now)
                {
                    return Json(new { success = false, message = "Cannot cancel a booking that has already started or passed" });
                }

                booking.booking_request_status = newStatus;

                var employee_id = HttpContext.Session.GetString("employee_id");
                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id);
                var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;

                if (int.TryParse(employee_id, out int empId))
                {
                    booking.booking_approved_by = empId;
                }

                var now = DateTime.Now;
                booking.booking_approved_on = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
                booking.modified_by = modifierName;
                booking.modified_date = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);

                _s1context.SaveChanges();

                return Json(new { success = true, message = $"Booking status updated to {status}" });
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
