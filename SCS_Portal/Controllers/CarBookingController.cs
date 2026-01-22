using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Controllers
{
    public class CarBookingController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;

        public CarBookingController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
        }

        [GAOnly]
        public IActionResult ManageCars()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.CarBookingManagement = "active";
            ViewBag.manageCars = "active";

            var cars = _s1context.MasCar.ToList();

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

            // COMBINE both lists (cars needing maintenance by either date OR mileage)
            var carsNeedingMaintenanceIds = carsNeedingMaintenanceDateIds
                .Union(carsNeedingMaintenanceMileageIds)
                .Distinct()
                .ToList();

            ViewBag.CarsNeedingMaintenanceIds = carsNeedingMaintenanceIds; // Combined (for table warning icon)
            ViewBag.CarsNeedingMaintenanceDateIds = carsNeedingMaintenanceDateIds; // For date warning in modal
            ViewBag.CarsNeedingMaintenanceMileageIds = carsNeedingMaintenanceMileageIds; // For mileage warning in modal

            return View(cars);
        }

        public IActionResult CarBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.CarBookingManagement = "active";
            ViewBag.carBooking = "active";

            var bookings = _s1context.TrnCarBooking.ToList();
            ViewBag.Cars = _s1context.MasCar
                .Where(c => c.car_isactive == true)
                .ToList();

            return View(bookings);
        }

        [AdminAndApproverOnly]
        public IActionResult ManageCarApproval(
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

            ViewBag.CarBookingManagement = "active";
            ViewBag.manageCarApproval = "active";

            var approverEmpId = HttpContext.Session.GetString("employee_id");
            if (string.IsNullOrEmpty(approverEmpId))
            {
                return RedirectToAction("Login", "Home");
            }

            var approverPerson = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == approverEmpId);

            if (approverPerson == null)
            {
                return RedirectToAction("Login", "Home");
            }

            var approverPersonId = approverPerson.PersonID;

            var approveGroups = _tigercontext.TAM_ApproveGroup
                .Where(g => g.personid1 == approverPersonId)
                .ToList();

            var groupCodes = approveGroups.Select(g => g.groupcode).ToList();

            var groupIds = _tigercontext.PNM_Group
                .Where(g => groupCodes.Contains(g.GroupCode))
                .Select(g => g.GroupID)
                .ToList();

            var allGroupEmpIds = _tigercontext.PNT_Person
                .Where(p => groupIds.Contains(p.GroupCode) && p.PersonCode != null)
                .Select(p => p.PersonCode)
                .ToList()
                .Where(code => int.TryParse(code, out _))
                .Select(code => int.Parse(code!))
                .Distinct()
                .ToList();

            var allStatusCounts = _s1context.TrnCarBooking
                .Where(b => b.car_booking_request_status != booking_request_status_type.pending)
                .GroupBy(b => b.car_booking_request_status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToList()
                .ToDictionary(x => x.Status, x => x.Count);

            var pendingCount = _s1context.TrnCarBooking
                .Count(b => allGroupEmpIds.Contains(b.emp_id) &&
                            b.car_booking_request_status == booking_request_status_type.pending);

            var totalPending = pendingCount;
            var totalApproved = allStatusCounts.GetValueOrDefault(booking_request_status_type.approved, 0);
            var totalRejected = allStatusCounts.GetValueOrDefault(booking_request_status_type.rejected, 0);
            var totalCanceled = allStatusCounts.GetValueOrDefault(booking_request_status_type.canceled, 0);

            // ✅ Fetch paginated data (4 queries - OPTIMAL)
            var pendingBookings = _s1context.TrnCarBooking
                .Where(b => allGroupEmpIds.Contains(b.emp_id) &&
                            b.car_booking_request_status == booking_request_status_type.pending)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((pendingPage - 1) * pendingPageSize)
                .Take(pendingPageSize)
                .ToList();

            var approvedBookings = _s1context.TrnCarBooking
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((approvedPage - 1) * approvedPageSize)
                .Take(approvedPageSize)
                .ToList();

            var rejectedBookings = _s1context.TrnCarBooking
                .Where(b => b.car_booking_request_status == booking_request_status_type.rejected)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((rejectedPage - 1) * rejectedPageSize)
                .Take(rejectedPageSize)
                .ToList();

            var canceledBookings = _s1context.TrnCarBooking
                .Where(b => b.car_booking_request_status == booking_request_status_type.canceled)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((canceledPage - 1) * canceledPageSize)
                .Take(canceledPageSize)
                .ToList();

            ViewBag.PendingBookings = pendingBookings;
            ViewBag.ApprovedBookings = approvedBookings;
            ViewBag.RejectedBookings = rejectedBookings;
            ViewBag.CanceledBookings = canceledBookings;

            ViewBag.TotalPending = totalPending;
            ViewBag.TotalApproved = totalApproved;
            ViewBag.TotalRejected = totalRejected;
            ViewBag.TotalCanceled = totalCanceled;

            ViewBag.PendingPage = pendingPage;
            ViewBag.ApprovedPage = approvedPage;
            ViewBag.RejectedPage = rejectedPage;
            ViewBag.CanceledPage = canceledPage;

            ViewBag.PendingPageSize = pendingPageSize;
            ViewBag.ApprovedPageSize = approvedPageSize;
            ViewBag.RejectedPageSize = rejectedPageSize;
            ViewBag.CanceledPageSize = canceledPageSize;

            // ✅ Get only related data for visible records (OPTIMAL)
            var allBookings = pendingBookings
                .Concat(approvedBookings)
                .Concat(rejectedBookings)
                .Concat(canceledBookings)
                .ToList();

            var carIds = allBookings.Select(b => b.car_id).Distinct().ToList();
            ViewBag.Cars = _s1context.MasCar
                .Where(c => carIds.Contains(c.car_id))
                .ToList();

            var empCodes = allBookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var approverCodes = allBookings
                .Where(b => b.car_booking_approved_by.HasValue)
                .Select(b => b.car_booking_approved_by!.Value.ToString())
                .Distinct()
                .ToList();

            var allEmpCodes = empCodes.Concat(approverCodes).Distinct().ToList();

            var employees = _tigercontext.PNT_Person
                .Where(p => allEmpCodes.Contains(p.PersonCode))
                .ToDictionary(p => int.Parse(p.PersonCode!), p => p.FnameE + " " + p.LnameE);

            ViewBag.Employees = employees;
            ViewBag.CurrentEmpId = int.Parse(approverEmpId);

            return View();
        }

        public IActionResult MyCarBooking(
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
            ViewBag.myCarBooking = "active";

            var employee_id_str = HttpContext.Session.GetString("employee_id");
            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                return RedirectToAction("Login", "Home");
            }

            var statusCounts = _s1context.TrnCarBooking
                .Where(b => b.emp_id == employee_id)
                .GroupBy(b => b.car_booking_request_status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToList()
                .ToDictionary(x => x.Status, x => x.Count);

            var totalPending = statusCounts.GetValueOrDefault(booking_request_status_type.pending, 0);
            var totalApproved = statusCounts.GetValueOrDefault(booking_request_status_type.approved, 0);
            var totalRejected = statusCounts.GetValueOrDefault(booking_request_status_type.rejected, 0);
            var totalCanceled = statusCounts.GetValueOrDefault(booking_request_status_type.canceled, 0);

            var pendingBookings = _s1context.TrnCarBooking
                .Where(b => b.emp_id == employee_id &&
                            b.car_booking_request_status == booking_request_status_type.pending)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((pendingPage - 1) * pendingPageSize)
                .Take(pendingPageSize)
                .ToList();

            var approvedBookings = _s1context.TrnCarBooking
                .Where(b => b.emp_id == employee_id &&
                            b.car_booking_request_status == booking_request_status_type.approved)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((approvedPage - 1) * approvedPageSize)
                .Take(approvedPageSize)
                .ToList();

            var rejectedBookings = _s1context.TrnCarBooking
                .Where(b => b.emp_id == employee_id &&
                            b.car_booking_request_status == booking_request_status_type.rejected)
                .OrderByDescending(b => b.car_booking_id)
                .Skip((rejectedPage - 1) * rejectedPageSize)
                .Take(rejectedPageSize)
                .ToList();

            var canceledBookings = _s1context.TrnCarBooking
                .Where(b => b.emp_id == employee_id &&
                            b.car_booking_request_status == booking_request_status_type.canceled)
                .OrderByDescending(b => b.car_booking_id)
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

            var carIds = allBookings.Select(b => b.car_id).Distinct().ToList();
            var cars = _s1context.MasCar
                .Where(c => carIds.Contains(c.car_id))
                .ToList();

            ViewBag.Cars = cars;

            var employees = _tigercontext.PNT_Person
                .Where(e => e.PersonCode == employee_id_str)
                .ToList();

            ViewBag.Employees = employees
                .Where(e => !string.IsNullOrEmpty(e.PersonCode) && int.TryParse(e.PersonCode, out _))
                .ToDictionary(e => int.Parse(e.PersonCode), e => e.FnameE + " " + e.LnameE);

            var carsReturnLate = _s1context.TrnCarBooking
                .Where(x => x.emp_id == employee_id
                    && x.car_returned_date == null
                    && x.car_booking_to < DateTime.Now
                    && x.car_booking_request_status == booking_request_status_type.approved)
                .Select(x => x.car_booking_id)
                .ToList();

            ViewBag.CarsReturnLate = carsReturnLate;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateCar(
            string car_license_plate,
            string car_category,
            string car_make,
            string car_model,
            int? car_year,
            string? car_vin,
            string? car_color,
            int? car_seat,
            string car_transmission,
            string car_fuel_type,
            bool car_isactive,
            DateOnly? car_latest_maintenance,
            DateOnly? car_next_maintenance,
            int? car_next_maintenance_mileage,
            int car_first_mileage,
            IFormFile car_image,
            IFormFile? car_image2,
            IFormFile? car_image3,
            IFormFile? car_image4,
            IFormFile? car_image5)
        {
            try
            {
                var model = new MasCarModel
                {
                    car_license_plate = car_license_plate,
                    car_make = car_make,
                    car_model = car_model,
                    car_year = car_year,
                    car_vin = car_vin,
                    car_color = car_color,
                    car_seat = car_seat,
                    car_isactive = car_isactive,
                    car_latest_maintenance = car_latest_maintenance,
                    car_next_maintenance = car_next_maintenance,
                    car_next_maintenance_mileage = car_next_maintenance_mileage,
                    car_first_mileage = car_first_mileage
                };

                // Parse transmission enum
                if (Enum.TryParse<car_transmission_type>(car_transmission, true, out var transmissionEnum))
                {
                    model.car_transmission = transmissionEnum;
                }
                else
                {
                    return Json(new { success = false, message = "Invalid transmission type" });
                }

                // Parse fuel type enum
                if (Enum.TryParse<car_fuel_type>(car_fuel_type, true, out var fuelTypeEnum))
                {
                    model.car_fuel_type = fuelTypeEnum;
                }
                else
                {
                    return Json(new { success = false, message = "Invalid fuel type" });
                }

                // Parse category enum
                if (Enum.TryParse<car_category_type>(car_category, true, out var categoryEnum))
                {
                    model.car_category = categoryEnum;
                }
                else
                {
                    return Json(new { success = false, message = "Invalid category" });
                }

                // Create directory if it doesn't exist
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "CarImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                // Handle all 5 image uploads
                var images = new[] { car_image, car_image2, car_image3, car_image4, car_image5 };
                var imageProperties = new[] { "car_image", "car_image2", "car_image3", "car_image4", "car_image5" };

                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i] != null && images[i].Length > 0)
                    {
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(images[i].FileName);
                        var filePath = Path.Combine(uploadPath, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            images[i].CopyTo(stream);
                        }

                        var relativePath = $"Images/CarImages/{fileName}";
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

                _s1context.MasCar.Add(model);
                _s1context.SaveChanges();

                return Json(new { success = true, message = "Car created successfully" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = innerMessage });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateCar(
            int car_id,
            string car_license_plate,
            string car_category,
            string car_make,
            string car_model,
            int? car_year,
            string? car_vin,
            string? car_color,
            int? car_seat,
            string car_transmission,
            string car_fuel_type,
            bool car_isactive,
            DateOnly? car_latest_maintenance,
            DateOnly? car_next_maintenance,
            int? car_next_maintenance_mileage,
            int car_first_mileage,
            IFormFile? car_image,
            IFormFile? car_image2,
            IFormFile? car_image3,
            IFormFile? car_image4,
            IFormFile? car_image5)
        {
            try
            {
                var car = _s1context.MasCar.Find(car_id);
                if (car == null)
                {
                    return Json(new { success = false, message = "Car not found" });
                }

                // Update basic fields
                car.car_license_plate = car_license_plate;
                car.car_make = car_make;
                car.car_model = car_model;
                car.car_year = car_year;
                car.car_vin = car_vin;
                car.car_color = car_color;
                car.car_seat = car_seat;
                car.car_isactive = car_isactive;
                car.car_latest_maintenance = car_latest_maintenance;
                car.car_next_maintenance = car_next_maintenance;
                car.car_next_maintenance_mileage = car_next_maintenance_mileage;
                car.car_first_mileage = car_first_mileage;

                // Parse category enum
                if (Enum.TryParse<car_category_type>(car_category, true, out var categoryEnum))
                {
                    car.car_category = categoryEnum;
                }
                else
                {
                    return Json(new { success = false, message = "Invalid category" });
                }

                // Parse transmission enum
                if (Enum.TryParse<car_transmission_type>(car_transmission, true, out var transmissionEnum))
                {
                    car.car_transmission = transmissionEnum;
                }
                else
                {
                    return Json(new { success = false, message = "Invalid transmission type" });
                }

                // Parse fuel type enum
                if (Enum.TryParse<car_fuel_type>(car_fuel_type, true, out var fuelTypeEnum))
                {
                    car.car_fuel_type = fuelTypeEnum;
                }
                else
                {
                    return Json(new { success = false, message = "Invalid fuel type" });
                }

                // Create directory if it doesn't exist
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "CarImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                // Handle all 5 image uploads
                var images = new[] { car_image, car_image2, car_image3, car_image4, car_image5 };
                var imageProperties = new[] { "car_image", "car_image2", "car_image3", "car_image4", "car_image5" };

                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i] != null && images[i].Length > 0)
                    {
                        // Get current image path from model
                        var property = car.GetType().GetProperty(imageProperties[i]);
                        var currentImagePath = property?.GetValue(car) as string;

                        // Delete old image if exists
                        if (!string.IsNullOrEmpty(currentImagePath))
                        {
                            var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", currentImagePath.TrimStart('/'));
                            if (System.IO.File.Exists(oldImagePath))
                            {
                                System.IO.File.Delete(oldImagePath);
                            }
                        }

                        // Save new image
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(images[i].FileName);
                        var filePath = Path.Combine(uploadPath, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            images[i].CopyTo(stream);
                        }

                        var relativePath = $"Images/CarImages/{fileName}";
                        property?.SetValue(car, relativePath);
                    }
                }

                // Set audit fields
                var employee_id = HttpContext.Session.GetString("employee_id");
                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id);
                car.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
                car.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

                _s1context.SaveChanges();

                return Json(new { success = true, message = "Car updated successfully" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = innerMessage });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteCar(int car_id)
        {
            try
            {
                var car = _s1context.MasCar.Find(car_id);
                if (car == null)
                {
                    return Json(new { success = false, message = "Car not found" });
                }

                // Delete all associated images if they exist
                var imageProperties = new[] { "car_image", "car_image2", "car_image3", "car_image4", "car_image5" };

                foreach (var propertyName in imageProperties)
                {
                    var property = car.GetType().GetProperty(propertyName);
                    var imagePath = property?.GetValue(car) as string;

                    if (!string.IsNullOrEmpty(imagePath))
                    {
                        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                        if (System.IO.File.Exists(fullPath))
                        {
                            System.IO.File.Delete(fullPath);
                        }
                    }
                }

                // Delete car from database
                _s1context.MasCar.Remove(car);
                _s1context.SaveChanges();

                return Json(new { success = true, message = "Car deleted successfully" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = innerMessage });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateCarBooking(TrnCarBookingModel model)
        {
            try
            {
                var employee_id_str = HttpContext.Session.GetString("employee_id");
                if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int emp_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                // Check for time conflicts with approved or pending bookings
                var hasConflict = _s1context.TrnCarBooking.Any(b =>
                    b.car_id == model.car_id &&
                    (b.car_booking_request_status == booking_request_status_type.approved ||
                     b.car_booking_request_status == booking_request_status_type.pending) &&
                    (
                        // New booking starts during existing booking
                        (model.car_booking_from >= b.car_booking_from && model.car_booking_from < b.car_booking_to) ||
                        // New booking ends during existing booking
                        (model.car_booking_to > b.car_booking_from && model.car_booking_to <= b.car_booking_to) ||
                        // New booking completely contains existing booking
                        (model.car_booking_from <= b.car_booking_from && model.car_booking_to >= b.car_booking_to)
                    )
                );

                if (hasConflict)
                {
                    return Json(new { success = false, message = "This time slot conflicts with an existing booking" });
                }

                if (model.car_booking_from < DateTime.Now)
                {
                    return Json(new
                    {
                        success = false,
                        message = $"Booking cannot be made for past dates or times."
                    });
                }

                var creator = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id_str);
                var creatorName = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id_str;

                var newBooking = new TrnCarBookingModel
                {
                    car_booking_title = model.car_booking_title,
                    car_booking_from = model.car_booking_from,
                    car_booking_to = model.car_booking_to,
                    car_id = model.car_id,
                    car_mileage_before = model.car_mileage_before,
                    car_mileage_after = 0,
                    car_booking_reason = model.car_booking_reason,
                    emp_id = emp_id,
                    car_booking_request_status = booking_request_status_type.pending,
                    created_by = creatorName,
                    created_date = DateTime.Now
                };

                _s1context.TrnCarBooking.Add(newBooking);
                _s1context.SaveChanges();

                // Send email to person1(first approver)
                try
                {
                    // Get requester's group
                    var requester = _tigercontext.PNT_Person
                        .FirstOrDefault(p => p.PersonCode == employee_id_str);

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
                            // Get person1's email from Authorize table
                            var person1Email = _s1context.Authorize
                                .Where(a => a.personID == approveGroup.personid1 && a.is_active == true && !string.IsNullOrEmpty(a.email))
                                .Select(a => a.email)
                                .FirstOrDefault();

                            var testEmail = "wongwarun.b@scseira.com";

                            if (!string.IsNullOrEmpty(testEmail))
                            {
                                var requesterName = $"{requester.FnameE} {requester.LnameE}";
                                var car = _s1context.MasCar.FirstOrDefault(c => c.car_id == model.car_id);
                                var carName = car?.car_license_plate ?? "N/A";
                                var carMake = car?.car_make;
                                var carModel = car?.car_model;

                                var approveUrl = $"{Request.Scheme}://{Request.Host}/api/CarBookingApi/ApproveBooking?id={newBooking.car_booking_id}";
                                var rejectUrl = $"{Request.Scheme}://{Request.Host}/api/CarBookingApi/RejectBooking?id={newBooking.car_booking_id}";

                                var subject = "Car Booking Request - Pending Your Approval";
                                var content = $@"
                                    A new car booking request requires your approval.<br><br>
                                    <strong>Requester:</strong> {requesterName}<br>
                                    <strong>Title:</strong> {model.car_booking_title}<br>
                                    <strong>Car:</strong> {carName} - {carMake} {carModel}<br>
                                    <strong>From:</strong> {model.car_booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                                    <strong>To:</strong> {model.car_booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                                    <strong>Reason:</strong> {model.car_booking_reason ?? "-"}<br><br>
                                    <table cellspacing='0' cellpadding='0'>
                                        <tr>
                                            <td align='center' style='padding-right: 10px;'>
                                                <table cellspacing='0' cellpadding='0'>
                                                    <tr>
                                                        <td align='center' bgcolor='#28a745' style='border-radius: 5px;'>
                                                            <a href='{approveUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                                                                ✓ Approve
                                                            </a>
                                                        </td>
                                                    </tr>
                                                </table>
                                            </td>
                                            <td align='center'>
                                                <table cellspacing='0' cellpadding='0'>
                                                    <tr>
                                                        <td align='center' bgcolor='#dc3545' style='border-radius: 5px;'>
                                                            <a href='{rejectUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                                                                ✗ Reject
                                                            </a>
                                                        </td>
                                                    </tr>
                                                </table>
                                            </td>
                                        </tr>
                                    </table>
                                ";

                                SendEmail("Approver", testEmail, "", subject, content, "Car Booking System");
                            }

                            //if (!string.IsNullOrEmpty(person1Email))
                            //{
                            //    var requesterName = $"{requester.FnameE} {requester.LnameE}";
                            //    var car = _s1context.MasCar.FirstOrDefault(c => c.car_id == model.car_id);
                            //    var carName = car?.car_license_plate ?? "N/A";
                            //    var carMake = car?.car_make;
                            //    var carModel = car?.car_model;

                            //    var approveUrl = $"{Request.Scheme}://{Request.Host}/api/CarBookingApi/ApproveBooking?id={newBooking.car_booking_id}";
                            //    var rejectUrl = $"{Request.Scheme}://{Request.Host}/api/CarBookingApi/RejectBooking?id={newBooking.car_booking_id}";

                            //    var subject = "Car Booking Request - Pending Your Approval";
                            //    var content = $@"
                            //        A new car booking request requires your approval.<br><br>
                            //        <strong>Requester:</strong> {requesterName}<br>
                            //        <strong>Title:</strong> {model.car_booking_title}<br>
                            //        <strong>Car:</strong> {carName} - {carMake} {carModel}<br>
                            //        <strong>From:</strong> {model.car_booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                            //        <strong>To:</strong> {model.car_booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                            //        <strong>Reason:</strong> {model.car_booking_reason ?? "-"}<br><br>
                            //        <table cellspacing='0' cellpadding='0'>
                            //            <tr>
                            //                <td align='center' style='padding-right: 10px;'>
                            //                    <table cellspacing='0' cellpadding='0'>
                            //                        <tr>
                            //                            <td align='center' bgcolor='#28a745' style='border-radius: 5px;'>
                            //                                <a href='{approveUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                            //                                    ✓ Approve
                            //                                </a>
                            //                            </td>
                            //                        </tr>
                            //                    </table>
                            //                </td>
                            //                <td align='center'>
                            //                    <table cellspacing='0' cellpadding='0'>
                            //                        <tr>
                            //                            <td align='center' bgcolor='#dc3545' style='border-radius: 5px;'>
                            //                                <a href='{rejectUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                            //                                    ✗ Reject
                            //                                </a>
                            //                            </td>
                            //                        </tr>
                            //                    </table>
                            //                </td>
                            //            </tr>
                            //        </table>
                            //    ";

                            //    SendEmail("Approver", person1Email, "", subject, content, "Car Booking System");
                            //}
                        }
                    }
                }
                catch (Exception emailEx)
                {
                    writeEventLog($"Failed to send email to person1: {emailEx.Message}");
                }

                return Json(new { success = true, message = "Car booking created successfully" });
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
        public IActionResult UpdateCarBooking(
            int car_booking_id,
            string car_booking_title,
            DateTime car_booking_from,
            DateTime car_booking_to,
            string? car_booking_reason)
        {
            try
            {
                var booking = _s1context.TrnCarBooking.Find(car_booking_id);
                if (booking == null)
                {
                    return Json(new { success = false, message = "Booking not found" });
                }

                var employee_id_str = HttpContext.Session.GetString("employee_id");
                if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int emp_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                // Verify user owns this booking
                if (booking.emp_id != emp_id)
                {
                    return Json(new { success = false, message = "You can only edit your own bookings" });
                }

                // Check for time overlap with other bookings for the same car (excluding current booking)
                var overlappingBooking = _s1context.TrnCarBooking
                    .Where(b => b.car_id == booking.car_id)
                    .Where(b => b.car_booking_id != car_booking_id)
                    .Where(b => b.car_booking_request_status == booking_request_status_type.pending ||
                                b.car_booking_request_status == booking_request_status_type.approved)
                    .Where(b => b.car_booking_from < car_booking_to && b.car_booking_to > car_booking_from)
                    .FirstOrDefault();

                if (overlappingBooking != null)
                {
                    var culture = System.Globalization.CultureInfo.InvariantCulture;
                    return Json(new
                    {
                        success = false,
                        message = $"This car is already booked from {overlappingBooking.car_booking_from.ToString("d MMM, HH:mm yyyy", culture)} to {overlappingBooking.car_booking_to.ToString("d MMM, HH:mm yyyy", culture)}. Please choose a different time."
                    });
                }

                booking.car_booking_title = car_booking_title;
                booking.car_booking_from = car_booking_from;
                booking.car_booking_to = car_booking_to;
                booking.car_booking_reason = car_booking_reason;
                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id_str);
                booking.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id_str;
                booking.modified_date = DateTime.Now;

                _s1context.SaveChanges();

                return Json(new { success = true, message = "Car booking updated successfully" });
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
        public IActionResult UpdateCarReturn(int car_booking_id, int car_mileage_after, DateTime car_returned_date)
        {
            try
            {
                var booking = _s1context.TrnCarBooking.Find(car_booking_id);
                if (booking == null)
                {
                    return Json(new { success = false, message = "Booking not found" });
                }

                var employee_id_str = HttpContext.Session.GetString("employee_id");
                if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int emp_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                // Verify user owns this booking
                if (booking.emp_id != emp_id)
                {
                    return Json(new { success = false, message = "You can only update your own bookings" });
                }

                // Check if already returned
                if (booking.car_mileage_after > 0)
                {
                    return Json(new { success = false, message = "This booking has already been marked as returned" });
                }

                // Validate mileage
                if (car_mileage_after <= booking.car_mileage_before)
                {
                    return Json(new { success = false, message = "Mileage after must be greater than mileage before" });
                }

                if (car_returned_date < booking.car_booking_from)
                {
                    return Json(new { success = false, message = "Cannot return before start time" });
                }

                if (car_returned_date > DateTime.Now)
                {
                    return Json(new { success = false, message = "Cannot return in the future" });
                }

                var modifier = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == employee_id_str);
                var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id_str;

                booking.car_mileage_after = car_mileage_after;
                booking.car_returned_date = car_returned_date;
                booking.modified_by = modifierName;
                booking.modified_date = DateTime.Now;

                _s1context.SaveChanges();

                var futureBookings = _s1context.TrnCarBooking
                    .Where(b => b.car_id == booking.car_id &&
                               b.car_booking_from >= booking.car_booking_to &&
                               b.car_booking_id != booking.car_booking_id)
                    .OrderBy(b => b.car_booking_from)
                    .ToList();

                foreach (var futureBooking in futureBookings)
                {
                    var latestBeforeFuture = _s1context.TrnCarBooking
                        .Where(b => b.car_id == booking.car_id &&
                                   b.car_booking_to <= futureBooking.car_booking_from &&
                                   b.car_mileage_after > 0)
                        .OrderByDescending(b => b.car_booking_to)
                        .FirstOrDefault();

                    if (latestBeforeFuture != null)
                    {
                        futureBooking.car_mileage_before = latestBeforeFuture.car_mileage_after;
                        futureBooking.modified_by = modifierName;
                        futureBooking.modified_date = DateTime.Now;
                    }
                }

                _s1context.SaveChanges();

                return Json(new { success = true, message = "Car return updated successfully" });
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
        public IActionResult UpdateCarBookingStatus(int car_booking_id, string status)
        {
            try
            {
                var booking = _s1context.TrnCarBooking.Find(car_booking_id);
                if (booking == null)
                {
                    return Json(new { success = false, message = "Booking not found" });
                }

                if (!Enum.TryParse<booking_request_status_type>(status, out var requestedStatus))
                {
                    return Json(new { success = false, message = "Invalid status value" });
                }

                if (requestedStatus == booking_request_status_type.canceled && booking.car_booking_from <= DateTime.Now)
                {
                    return Json(new { success = false, message = "Cannot cancel a booking that has already started or passed" });
                }

                var employee_id = HttpContext.Session.GetString("employee_id");

                // Get approver's full name
                var approver = _tigercontext.PNT_Person
                    .FirstOrDefault(p => p.PersonCode == employee_id);
                var approverName = approver != null ? $"{approver.FnameE} {approver.LnameE}" : employee_id;

                booking.car_booking_request_status = requestedStatus;

                if (int.TryParse(employee_id, out int empId))
                {
                    booking.car_booking_approved_by = empId;
                }

                var now = DateTime.Now;
                booking.car_booking_approved_on = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
                booking.modified_by = approverName;
                booking.modified_date = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);

                _s1context.SaveChanges();

                // Send email to all users in email_group when booking is approved
                if (requestedStatus == booking_request_status_type.approved)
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
                                .FirstOrDefault(p => p.PersonCode == booking.emp_id.ToString());
                            var requesterName = requester != null ? $"{requester.FnameE} {requester.LnameE}" : "User";

                            // Get car info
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

                            // First email as TO, rest as CC
                            var toEmail = emails.First();
                            var ccEmails = emails.Skip(1).ToList();
                            var cc = ccEmails.Any() ? string.Join(",", ccEmails) : "";

                            SendEmail("General Administration Team", toEmail!, cc, subject, content, "Car Booking System");
                        }
                    }
                    catch (Exception emailEx)
                    {
                        writeEventLog($"Failed to send approval email: {emailEx.Message}");
                    }
                }

                return Json(new { success = true, message = $"Booking status updated to {requestedStatus}" });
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
