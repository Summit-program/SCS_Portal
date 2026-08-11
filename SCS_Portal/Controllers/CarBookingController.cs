using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.CarBooking;
using SCS_Portal.Services.SharedServices;

namespace SCS_Portal.Controllers
{
    public class CarBookingController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ICarBookingService _carBookingService;

        public CarBookingController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, ICarBookingService carBookingService) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
            _carBookingService = carBookingService;
        }

        public IActionResult CarSecurityView()
        {
            ViewData["HideNavbar"] = true;

            var today = DateTime.Today;
            var todayStart = today;
            var todayEnd = today.AddDays(1);

            var bookings = _s1context.TrnCarBooking
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved
                        && b.car_booking_from < todayEnd
                        && b.car_booking_to >= todayStart)
                .ToList();

            ViewBag.Cars = _s1context.MasCar
                .Where(c => c.car_isactive == true)
                .ToList();

            var empIds = bookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            // Tiger HR can hold duplicate/ghost rows per PersonCode; de-dup preferring the
            // active row so ToDictionary can't throw on a duplicate key.
            var empNames = _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && empIds.Contains(p.PersonCode))
                .Select(p => new { p.PersonCode, FullName = p.FnameE + " " + p.LnameE, p.ResignStatus, p.ChkDeletePerson })
                .AsEnumerable()
                .GroupBy(p => p.PersonCode!)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.ChkDeletePerson)
                          .ThenByDescending(x => x.ResignStatus)
                          .First().FullName);
            ViewBag.EmpNames = empNames;

            return View(bookings);
        }

        public IActionResult ManageCars()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var cars = _s1context.MasCar.ToList();
            var today = DateOnly.FromDateTime(DateTime.Today);

            // Cars needing maintenance by DATE — no booking required, just check the date
            var carsNeedingMaintenanceDateIds = cars
                .Where(c => c.car_isactive == true
                    && c.car_next_maintenance.HasValue
                    && c.car_next_maintenance <= today)
                .Select(c => c.car_id)
                .ToList();

            // Cars needing maintenance by MILEAGE — latest booking mileage OR first_mileage
            var latestMileages = _s1context.TrnCarBooking
                .Where(b => b.car_mileage_after > 0)
                .GroupBy(b => b.car_id)
                .Select(g => new { CarId = g.Key, MaxMileage = g.Max(b => b.car_mileage_after) })
                .ToDictionary(x => x.CarId, x => x.MaxMileage);

            var carsNeedingMaintenanceMileageIds = cars
                .Where(c => c.car_isactive == true && c.car_next_maintenance_mileage.HasValue)
                .Where(c =>
                {
                    var mileage = latestMileages.TryGetValue(c.car_id, out var m) ? m : c.car_first_mileage;
                    return mileage >= c.car_next_maintenance_mileage;
                })
                .Select(c => c.car_id)
                .ToList();

            var carsNeedingMaintenanceIds = carsNeedingMaintenanceDateIds
                .Union(carsNeedingMaintenanceMileageIds)
                .ToList();

            ViewBag.CarsNeedingMaintenanceIds = carsNeedingMaintenanceIds; // Combined (for table warning icon)
            ViewBag.CarsNeedingMaintenanceDateIds = carsNeedingMaintenanceDateIds; // For date warning in modal
            ViewBag.CarsNeedingMaintenanceMileageIds = carsNeedingMaintenanceMileageIds; // For mileage warning in modal

            return View(cars);
        }

        public IActionResult CarBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var bookings = _s1context.TrnCarBooking.ToList();
            ViewBag.Cars = _s1context.MasCar
                .Where(c => c.car_isactive == true)
                .ToList();

            return View(bookings);
        }

        public IActionResult ManageCarApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var approverEmpId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(approverEmpId))
            {
                return RedirectToAction("Login", "Home");
            }

            var approverPerson = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == approverEmpId);

            if (approverPerson == null)
                return RedirectToAction("Login", "Home");

            ViewData["isCarAdmin"]    = HasPermission("SysAdmin.CarApproval");
            ViewData["isCarApprover"] = HasPermission("Car.Approve");
            return View();
        }

        public IActionResult AdminManageCarApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        public IActionResult MyCarBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employee_id_str = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employee_id_str) || !int.TryParse(employee_id_str, out int employee_id))
            {
                return RedirectToAction("Login", "Home");
            }

            ViewBag.EmployeeId = employee_id;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCar(CreateCarRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _carBookingService.CreateCarAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = innerMessage });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCar(UpdateCarRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _carBookingService.UpdateCarAsync(request, employee_id);
                return Json(new { success = result.success, message = result.message });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = innerMessage });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCar(int car_id)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _carBookingService.DeleteCar(car_id);
                return Json(new { success = result, message = "Car deleted successfully!" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = innerMessage });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCarBooking(TrnCarBookingModel request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var result = await _carBookingService.CreateCarBookingAsync(request, employee_id, baseUrl);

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
                            result.emailData.title,
                            result.emailData.ToEmail,
                            result.emailData.CcEmails,
                            result.emailData.Subject,
                            result.emailData.Content,
                            "Car Booking System"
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
        public async Task<IActionResult> UpdateCarBooking(UpdateCarBookingRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _carBookingService.UpdateCarBookingAsync(request, employee_id);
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
        public async Task<IActionResult> UpdateCarReturn(UpdateCarReturnRequest request)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Employee ID not found in session" });
                }

                var result = await _carBookingService.UpdateCarReturn(request, employee_id);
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
        public async Task<IActionResult> UpdateCarBookingStatus(int car_booking_id, string status)
        {
            try
            {
                var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
                if (string.IsNullOrEmpty(employee_id))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                var result = await _carBookingService.UpdateCarBookingStatusAsync(car_booking_id, status, employee_id);

                if (!result.success)
                {
                    return Json(new { success = false, message = result.message });
                }

                // Send email if emailData is returned (approval notification)
                if (result.emailData != null)
                {
                    try
                    {
                        SendEmail(
                            "General Administration Team",
                            result.emailData.ToEmail,
                            result.emailData.CcEmails,
                            result.emailData.Subject,
                            result.emailData.Content,
                            "Car Booking System"
                        );
                    }
                    catch (Exception emailEx)
                    {
                        writeEventLog($"Failed to send approval email: {emailEx.Message}");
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
    }
}
