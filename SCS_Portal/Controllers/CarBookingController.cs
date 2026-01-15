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

        [AdminOnly]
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
            ViewBag.Cars = _s1context.MasCar.ToList();

            return View(bookings);
        }

        [AdminOnly]
        public IActionResult ManageCarApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.CarBookingManagement = "active";
            ViewBag.manageCarApproval = "active";

            var bookings = _s1context.TrnCarBooking.ToList();
            ViewBag.Cars = _s1context.MasCar.ToList();

            var empCodes = bookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var employees = _tigercontext.PNT_Person
                .Where(p => empCodes.Contains(p.PersonCode))
                .ToDictionary(p => int.Parse(p.PersonCode), p => p.FnameE + " " + p.LnameE);

            ViewBag.Employees = employees;

            return View(bookings);
        }

        public IActionResult MyCarBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.IndexPersonnal = "active";
            ViewBag.myCarBooking = "active";

            var employee_id_str = HttpContext.Session.GetString("employee_id");

            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                return RedirectToAction("Login", "Home");
            }

            var bookings = _s1context.TrnCarBooking
                .Where(b => b.emp_id == employee_id)
                .ToList();

            var carIds = bookings.Select(b => b.car_id).Distinct().ToList();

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

            return View(bookings);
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
                model.created_by = employee_id;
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
                car.modified_by = employee_id;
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

                // Check for time conflicts with approved bookings
                var hasConflict = _s1context.TrnCarBooking.Any(b =>
                    b.car_id == model.car_id &&
                    b.car_booking_request_status == booking_request_status_type.approved &&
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
                    return Json(new { success = false, message = "This time slot conflicts with an existing approved booking" });
                }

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
                    created_by = employee_id_str,
                    created_date = DateTime.Now
                };

                _s1context.TrnCarBooking.Add(newBooking);
                _s1context.SaveChanges();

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
                booking.modified_by = employee_id_str;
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

                booking.car_mileage_after = car_mileage_after;
                booking.car_returned_date = car_returned_date;
                booking.modified_by = employee_id_str;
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
                        futureBooking.modified_by = employee_id_str;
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

                if (!Enum.TryParse<booking_request_status_type>(status, out var newStatus))
                {
                    return Json(new { success = false, message = "Invalid status value" });
                }

                if (newStatus == booking_request_status_type.canceled && booking.car_booking_from <= DateTime.Now)
                {
                    return Json(new { success = false, message = "Cannot cancel a booking that has already started or passed" });
                }

                booking.car_booking_request_status = newStatus;

                var employee_id = HttpContext.Session.GetString("employee_id");
                if (int.TryParse(employee_id, out int empId))
                {
                    booking.car_booking_approved_by = empId;
                }

                var now = DateTime.Now;
                booking.car_booking_approved_on = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
                booking.modified_by = employee_id;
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
