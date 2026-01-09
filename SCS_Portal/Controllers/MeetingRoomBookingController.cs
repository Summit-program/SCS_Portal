using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;
using System.Data;
using System.Text.RegularExpressions;

namespace SCS_Portal.Controllers
{
    public class MeetingRoomBookingController : BaseController
    {
        private readonly ApplicationDBContext _context;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _pgcontext;

        public MeetingRoomBookingController(ApplicationDBContext context, S1DigitalizeDBContext pgcontext, IConfiguration config) : base(config, context, pgcontext)
        {
            _context = context;
            _pgcontext = pgcontext;
            _config = config;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult ManageRooms()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageRooms = "active";

            var rooms = _pgcontext.MasMeetingRoom.ToList();
            return View(rooms);
        }

        public IActionResult ManageEquipments()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageEquipments = "active";

            var equipments = _pgcontext.MasEquipment.ToList();
            ViewBag.Rooms = _pgcontext.MasMeetingRoom.ToList();
            return View(equipments);
        }

        public IActionResult ManageApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.manageApproval = "active";

            var bookings = _pgcontext.TrnBooking.ToList();
            ViewBag.Booking = _pgcontext.MasMeetingRoom.ToList();

            // Get employee names from ApplicationDBContext using PersonCode
            var empCodes = bookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var employees = _context.PNT_Person
                .Where(p => empCodes.Contains(p.PersonCode))
                .ToDictionary(p => int.Parse(p.PersonCode), p => p.FnameE + " " + p.LnameE);

            ViewBag.Employees = employees;

            return View(bookings);
        }

        public IActionResult RoomBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.MeetingRoomManagement = "active";
            ViewBag.roomBooking = "active";

            var bookings = _pgcontext.TrnBooking.ToList();
            ViewBag.Booking = _pgcontext.MasMeetingRoom.ToList();

            // Get employee names from ApplicationDBContext using PersonCode
            var empCodes = bookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var employees = _context.PNT_Person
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

        public IActionResult MyBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.IndexPersonnel = "active";
            ViewBag.myBooking = "active";


            var employee_id_str = HttpContext.Session.GetString("employee_id");

            // Parse string to int
            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                return RedirectToAction("Login", "Home");
            }

            var bookings = _pgcontext.TrnBooking
                .Where(b => b.emp_id == employee_id)
                .ToList();

            var roomIds = bookings.Select(b => b.meeting_room_id).Distinct().ToList();

            var rooms = _pgcontext.MasMeetingRoom
                .Where(m => roomIds.Contains(m.meeting_room_id))
                .ToList();

            ViewBag.Booking = rooms;

            var employees = _context.PNT_Person
                .Where(e => e.PersonCode == employee_id_str)
                .ToList();
            ViewBag.Employees = employees
                .Where(e => !string.IsNullOrEmpty(e.PersonCode) && int.TryParse(e.PersonCode, out _))
                .ToDictionary(e => int.Parse(e.PersonCode), e => e.FnameE + " " + e.LnameE);

            return View(bookings);
        }

        [HttpGet]
        public IActionResult GetEquipmentByRoom(int roomId)
        {
            try
            {
                var equipment = _pgcontext.MasEquipment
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

        [HttpGet]
        public async Task<IActionResult> Photo(string empId)
        {
            var photo = await _context.PNT_Person
                .Where(e => e.PersonCode == empId)
                .Select(e => e.PersonPic)
                .FirstOrDefaultAsync();


            if (photo == null || photo.Length == 0)
                return NotFound("No photo");

            var contentType = DetectImageContentType(photo);
            return File(photo, contentType);
        }

        private static string DetectImageContentType(byte[] bytes)
        {
            if (bytes.Length >= 4 &&
                bytes[0] == 0xFF && bytes[1] == 0xD8) return "image/jpeg";           // JPEG
            if (bytes.Length >= 8 &&
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return "image/png"; // PNG
            if (bytes.Length >= 6 &&
                bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46) return "image/gif"; // GIF
            if (bytes.Length >= 2 &&
                bytes[0] == 0x42 && bytes[1] == 0x4D) return "image/bmp";            // BMP
            return "application/octet-stream";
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
                model.created_by = employee_id;
                model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                model.modified_by = null;
                model.modified_date = null;

                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return Json(new { success = false, message = "Invalid data: " + string.Join(", ", errors) });
                }

                _pgcontext.MasMeetingRoom.Add(model);
                _pgcontext.SaveChanges();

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
                var room = _pgcontext.MasMeetingRoom.Find(meeting_room_id);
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
                room.modified_by = employee_id;
                room.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _pgcontext.SaveChanges();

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
                var room = _pgcontext.MasMeetingRoom.Find(meeting_room_id);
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
                _pgcontext.MasMeetingRoom.Remove(room);
                _pgcontext.SaveChanges();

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
                model.created_by = employee_id;
                model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                model.modified_by = null;
                model.modified_date = null;

                _pgcontext.MasEquipment.Add(model);
                _pgcontext.SaveChanges();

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
                var equipment = _pgcontext.MasEquipment.Find(equipment_id);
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
                equipment.modified_by = employee_id;
                equipment.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _pgcontext.SaveChanges();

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
                var equipment = _pgcontext.MasEquipment.Find(equipment_id);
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
                _pgcontext.MasEquipment.Remove(equipment);
                _pgcontext.SaveChanges();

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
                var overlappingBooking = _pgcontext.TrnBooking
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
                model.created_by = employee_id_str;
                model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
                model.modified_by = null;
                model.modified_date = null;

                _pgcontext.TrnBooking.Add(model);
                _pgcontext.SaveChanges();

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
                var booking = _pgcontext.TrnBooking.Find(booking_id);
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
                var overlappingBooking = _pgcontext.TrnBooking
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
                booking.modified_by = employee_id_str;
                booking.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _pgcontext.SaveChanges();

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
                var booking = _pgcontext.TrnBooking.Find(booking_id);
                if (booking == null)
                {
                    return Json(new { success = false, message = "Booking not found" });
                }

                if (booking.booking_from <= DateTime.Now)
                {
                    return Json(new { success = false, message = "Cannot cancel a booking that has already started or passed" });
                }

                // Parse and update status
                if (Enum.TryParse<booking_request_status_type>(status, out var newStatus))
                {
                    booking.booking_request_status = newStatus;

                    // Set audit fields
                    var employee_id = HttpContext.Session.GetString("employee_id");
                    if (int.TryParse(employee_id, out int empId))
                    {
                        booking.booking_approved_by = empId;
                    }
                    var now = DateTime.Now;
                    booking.booking_approved_on = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
                    booking.modified_by = employee_id;
                    booking.modified_date = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);

                    _pgcontext.SaveChanges();

                    return Json(new { success = true, message = $"Booking status updated to {status}" });
                }
                else
                {
                    return Json(new { success = false, message = "Invalid status value" });
                }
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
    }
}
