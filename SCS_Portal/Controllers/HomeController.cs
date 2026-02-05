using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;
using System;
using System.Diagnostics;
using SCS_Portal.Helpers;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers
{
    public class HomeController : BaseController
    {
        private readonly ApplicationDBContext _context;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IConfiguration _config;
        private readonly IDashboardService _dashboardService;

        public HomeController(ApplicationDBContext context, S1DigitalizeDBContext s1context, IConfiguration config, IDashboardService dashboardService) : base(config, context, s1context)
        {
            _context = context;
            _s1context = s1context;
            _config = config;
            _dashboardService = dashboardService;
        }

        public async Task<IActionResult> Index(string? id, int period = 30)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var model = await _dashboardService.GetDashboardAsync(period);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadExcel()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var vm = await _dashboardService.GetDashboardAsync(30);

            var dashboardData = new DashboardData
            {
                TodayRoomBookings = vm.TodayRoomBookings,
                TodayCarBookings = vm.TodayCarBookings,
                ActiveBookings = vm.ActiveBookings,
                PendingApprovals = vm.PendingApprovals,
                OccupancyRate = vm.OccupancyRatePeriod,
                AvgMeetingDuration = vm.AvgMeetingDuration,
                CancellationRate = vm.CancellationRate,
                CarUtilizationRate = vm.CarUtilizationRatePeriod,
                AvgCarBookingDuration = vm.AvgCarBookingDuration,
                CarCancellationRate = vm.CarCancellationRate,
                OccupiedRooms = vm.OccupiedRooms,
                AvailableRooms = vm.AvailableRooms,
                TotalRooms = vm.TotalRooms,
                ReservedRooms = vm.ReservedRooms,
                UsedCars = vm.UsedCars,
                AvailableCars = vm.AvailableCars,
                TotalCars = vm.TotalCars,
                ReservedCars = vm.ReservedCars,
                RecentRoomBookings = vm.RecentBookings.Select(b => new RoomBookingData
                {
                    BookingId = b.booking_id,
                    Title = b.booking_title,
                    RoomName = b.RoomName,
                    FromDate = b.booking_from,
                    ToDate = b.booking_to,
                    Participants = b.booking_participant_number,
                    Status = b.booking_request_status
                }).ToList(),
                RecentCarBookings = vm.RecentCarBookings.Select(b => new CarBookingData
                {
                    BookingId = b.car_booking_id,
                    Title = b.car_booking_title,
                    CarMake = b.CarMake,
                    CarModel = b.CarModel,
                    CarPlate = b.CarPlate,
                    FromDate = b.car_booking_from,
                    ToDate = b.car_booking_to,
                    Reason = b.car_booking_reason,
                    Status = b.car_booking_request_status
                }).ToList()
            };

            var excelBytes = ExportToExcel.GenerateDashboardExcel(dashboardData);
            var fileName = $"Dashboard_Report_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult TestDB()
        {
            try
            {
                bool sqlConnected = _context.Database.CanConnect();
                bool pgConnected = _s1context.Database.CanConnect();

                return Content(
                    $"SQL Server: {(sqlConnected ? "Connected" : "Failed")} | " +
                    $"Postgres: {(pgConnected ? "Connected" : "Failed")}"
                );
            }
            catch (Exception ex)
            {
                return Content($"Error checking DB connections: {ex.Message}");
            }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
        public IActionResult Login()
        {
            // Check if user already has a session
            var sessionEmployeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (!string.IsNullOrEmpty(sessionEmployeeId))
            {
                // User is already logged in via session
                return RedirectToAction("Index", "Home");
            }

            // Check for Remember Me cookie
            if (HttpContext.Request.Cookies.TryGetValue(SessionKeys.EmployeeId, out var cookieEncrypted))
            {
                try
                {
                    var cookieEmployeeId = CookieProtector.Unprotect(cookieEncrypted);

                    // Verify the employee still exists in database
                    var employee = _context.PNT_Person.FirstOrDefault(e => e.PersonCode == cookieEmployeeId && e.ResignStatus == true);
                    if (employee != null)
                    {
                        // Restore session from cookie
                        HttpContext.Session.SetString(SessionKeys.EmployeeId, cookieEmployeeId);
                        // Redirect to home
                        return RedirectToAction("Index", "Home");
                    }
                    else
                    {
                        // Employee not found, delete invalid cookie
                        Response.Cookies.Delete(SessionKeys.EmployeeId);
                    }
                }
                catch
                {
                    // Cookie was tampered with or from old unencrypted format — delete it
                    Response.Cookies.Delete(SessionKeys.EmployeeId);
                }
            }

            ViewBag.activeList = "active";
            return View();
        }

        public IActionResult Logout()
        {
            HttpContext.Session.SetString(SessionKeys.EmployeeId, "");

            // Clear Remember Me cookie
            if (HttpContext.Request.Cookies.ContainsKey(SessionKeys.EmployeeId))
            {
                Response.Cookies.Delete(SessionKeys.EmployeeId);
            }

            return RedirectToAction("Login", "Home");
        }

        [HttpPost]
        public IActionResult LoginSubmit(string empID, string password, bool rememberMe = false)
        {
            if (string.IsNullOrEmpty(empID) || string.IsNullOrEmpty(password))
            {
                return Json(new { success = false, message = "Username or password cannot be empty" });
            }

            var user = _context.PNT_Person.FirstOrDefault(u => u.PersonCode == empID);

            if (user == null || user.ResignStatus == false)
            {
                return Json(new { success = false, message = "User not found or inactive" });
            }

            var userPassword = _context.ADM_UserPws.FirstOrDefault(p => p.PersonID == user.PersonID);

            if (userPassword == null)
            {
                return Json(new { success = false, message = "Password not found" });
            }

            if (userPassword.Pws != password)
            {
                return Json(new { success = false, message = "Invalid password" });
            }

            HttpContext.Session.SetString(SessionKeys.EmployeeId, user.PersonCode);

            // If Remember Me is checked, set a persistent cookie
            if (rememberMe)
            {
                var cookieOptions = new CookieOptions
                {
                    Expires = DateTimeOffset.Now.AddDays(30),
                    HttpOnly = true,
                    Secure = HttpContext.Request.IsHttps,
                    SameSite = SameSiteMode.Lax
                };
                Response.Cookies.Append(SessionKeys.EmployeeId, CookieProtector.Protect(user.PersonCode), cookieOptions);
            }

            return Json(new { success = true, employee_id = user.PersonCode });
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
       
    }


}