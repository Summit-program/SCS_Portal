using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.ServiceInterfaces;
using SCS_Portal.Services.Services;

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
            var empNames = _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && empIds.Contains(p.PersonCode))
                .ToDictionary(p => p.PersonCode!, p => p.FnameE + " " + p.LnameE);
            ViewBag.EmpNames = empNames;

            return View(bookings);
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

        [AdminOrApproverOnly]
        public IActionResult ManageCarApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.CarBookingManagement = "active";
            ViewBag.manageCarApproval = "active";

            var approverEmpId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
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

            return View();
        }

        public IActionResult MyCarBooking()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.IndexPersonnal = "active";
            ViewBag.myCarBooking = "active";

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
