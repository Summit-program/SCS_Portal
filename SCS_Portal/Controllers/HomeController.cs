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

            if (employee.PersonPic == null)
            {
                TempData["no_signature"] = true;
                return RedirectToAction("SignatureCapture", "Personnel");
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

            var userPassword = _context.ADM_UserPws.FirstOrDefault(p => p.PersonID == user.PersonID);

            if (userPassword == null)
            {
                return Json(new { success = false, message = "Password not found" });
            }

            if (userPassword.Pws != password)
            {
                return Json(new { success = false, message = "Invalid password" });
            }

            HttpContext.Session.SetString("employee_id", user.PersonCode);

            // If Remember Me is checked, set a persistent cookie
            if (rememberMe)
            {
                var cookieOptions = new CookieOptions
                {
                    Expires = DateTimeOffset.Now.AddYears(10), // Cookie lasts 10 years
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Lax
                };
                Response.Cookies.Append("employee_id", user.PersonCode, cookieOptions);
            }

            return Json(new { success = true, employee_id = user.PersonCode });
        }

    }    

    
}