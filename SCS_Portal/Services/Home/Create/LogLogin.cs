using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Home
{
    public partial class HomeService
    {
        public async Task LogLoginAsync(string empId, bool success, string? failReason, string? ipAddress, string? userAgent)
        {
            try
            {
                var empName = await GetEmployeeNameAsync(empId);
                var (browser, os, deviceType) = ParseUserAgent(userAgent);

                _s1context.TrnLogin.Add(new TrnLoginModel
                {
                    emp_id            = empId,
                    login_datetime    = DateTime.Now,
                    login_ip_address  = ipAddress,
                    login_user_agent  = userAgent?.Length > 300 ? userAgent[..300] : userAgent,
                    login_browser     = browser,
                    login_os          = os,
                    login_device_type = deviceType,
                    login_is_success  = success,
                    login_fail_reason = failReason,
                    created_by        = empName,
                    created_date      = DateTime.Now
                });
                await _s1context.SaveChangesAsync();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[LogLogin ERROR] " + ex.Message + " | " + ex.InnerException?.Message); }
        }

        private static (string browser, string os, string deviceType) ParseUserAgent(string? ua)
        {
            if (string.IsNullOrEmpty(ua)) return ("Unknown", "Unknown", "Desktop");

            string browser;
            if      (ua.Contains("Edg/"))                                   browser = "Edge";
            else if (ua.Contains("OPR/") || ua.Contains("Opera"))          browser = "Opera";
            else if (ua.Contains("Chrome/"))                                browser = "Chrome";
            else if (ua.Contains("Firefox/"))                               browser = "Firefox";
            else if (ua.Contains("Safari/") && !ua.Contains("Chrome"))     browser = "Safari";
            else                                                             browser = "Other";

            string os;
            if      (ua.Contains("Windows NT"))  os = "Windows";
            else if (ua.Contains("Android"))     os = "Android";
            else if (ua.Contains("iPhone"))      os = "iOS";
            else if (ua.Contains("iPad"))        os = "iPadOS";
            else if (ua.Contains("Mac OS X"))    os = "macOS";
            else if (ua.Contains("Linux"))       os = "Linux";
            else                                  os = "Other";

            string deviceType = (ua.Contains("Mobi") && ua.Contains("; wv)")) ? "Handheld"
                               : ua.Contains("Mobi")    ? "Mobile"
                               : ua.Contains("Tablet") || ua.Contains("iPad") ? "Tablet"
                               : "Desktop";

            return (browser, os, deviceType);
        }
    }
}
