using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models;
using System;
using System.Diagnostics;

namespace SCS_Portal.Controllers
{
    public class HomeController : BaseController
    {
        private readonly ApplicationDBContext _context;
        private readonly S1DigitalizeDBContext _pgcontext;
        private readonly IConfiguration _config;

        public HomeController(ApplicationDBContext context, S1DigitalizeDBContext pgcontext, IConfiguration config) : base(config, context, pgcontext)
        {
            _context = context;
            _pgcontext = pgcontext;
            _config = config;
        }

        public IActionResult Index(string? id)
        {
            if (ViewData["dept"] == null)
            {
                ViewData["dept"] = "General Administration";
            }
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employee_id = HttpContext.Session.GetString("employee_id");
            var employee = _context.PNT_Person.FirstOrDefault(e => e.PersonCode == employee_id);

            if (employee == null)
            {
                return View();
            }

            return View();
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
                bool pgConnected = _pgcontext.Database.CanConnect();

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
            var sessionEmployeeId = HttpContext.Session.GetString("employee_id");
            if (!string.IsNullOrEmpty(sessionEmployeeId))
            {
                // User is already logged in via session
                return RedirectToAction("Index", "Home");
            }

            // Check for Remember Me cookie
            if (HttpContext.Request.Cookies.TryGetValue("employee_id", out var cookieEmployeeId))
            {
                // Verify the employee still exists in database
                var employee = _context.PNT_Person.FirstOrDefault(e => e.PersonCode == cookieEmployeeId);
                if (employee != null)
                {
                    // Restore session from cookie
                    HttpContext.Session.SetString("employee_id", cookieEmployeeId);
                    // Redirect to home
                    return RedirectToAction("Index", "Home");
                }
                else
                {
                    // Employee not found, delete invalid cookie
                    Response.Cookies.Delete("employee_id");
                }
            }

            ViewBag.activeList = "active";
            return View();
        }

        public IActionResult Logout()
        {
            HttpContext.Session.SetString("employee_id", "");

            // Clear Remember Me cookie
            if (HttpContext.Request.Cookies.ContainsKey("employee_id"))
            {
                Response.Cookies.Delete("employee_id");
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

            if (user == null)
            {
                return Json(new { success = false, message = "User not found or inactive" });
            }

            //var userPassword = _context.ADM_UserPws.FirstOrDefault(p => p.PersonID == user.PersonID);

            //if (userPassword == null)
            //{
            //    return Json(new { success = false, message = "Password not found" });
            //}

            //if (userPassword.Pws != password)
            //{
            //    return Json(new { success = false, message = "Invalid password" });
            //}

            HttpContext.Session.SetString("employee_id", user.PersonCode);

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
                Response.Cookies.Append("employee_id", user.PersonCode, cookieOptions);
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