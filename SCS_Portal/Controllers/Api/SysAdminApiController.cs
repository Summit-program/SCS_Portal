using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/sysadmin")]
    [ApiController]
    public class SysAdminApiController : BaseController
    {
        private readonly IDataTableService _dataTableService;

        public SysAdminApiController(IConfiguration config, ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context, IDataTableService dataTableService)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
        }

        [HttpGet("login-log")]
        public IActionResult GetLoginLog(
            int page = 1,
            int pageSize = 10,
            string sortCol = "login_id",
            string sortDir = "desc",
            string? search = null,
            string? isSuccess = null,
            string? fromDate = null,
            string? toDate = null)
        {
            var personCode = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(personCode))
                return Unauthorized(new { success = false, message = "Unauthorized" });

            var person = _tigercontext.PNT_Person.AsNoTracking()
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);
            var isAdmin = person != null && _s1context.MasAuthorize.AsNoTracking()
                .Any(a => a.personID == person.PersonID && a.role_id == AppConstants.RoleIds.Admin && a.is_active == true);
            if (!isAdmin)
                return StatusCode(403, new { success = false, message = "Forbidden" });

            try
            {
                var query = _s1context.TrnLogin.AsNoTracking();

                if (!string.IsNullOrWhiteSpace(isSuccess) && bool.TryParse(isSuccess, out var successFilter))
                    query = query.Where(l => l.login_is_success == successFilter);

                if (DateTime.TryParse(fromDate, out var from))
                    query = query.Where(l => l.login_datetime >= from);

                if (DateTime.TryParse(toDate, out var to))
                    query = query.Where(l => l.login_datetime < to.AddDays(1));

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var idMatch = int.TryParse(search, out var searchId);
                    query = query.Where(l =>
                        (idMatch && l.login_id == searchId) ||
                        (l.emp_id != null && l.emp_id.Contains(search)) ||
                        (l.login_ip_address != null && l.login_ip_address.Contains(search)) ||
                        (l.login_browser != null && l.login_browser.Contains(search)) ||
                        (l.login_os != null && l.login_os.Contains(search)) ||
                        (l.login_device_type != null && l.login_device_type.Contains(search)) ||
                        (l.login_fail_reason != null && l.login_fail_reason.Contains(search)));
                }

                var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);

                var data = result.Data.Select(l => new
                {
                    l.login_id,
                    l.emp_id,
                    login_datetime = l.login_datetime.ToString("dd MMM yy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    l.login_ip_address,
                    l.login_browser,
                    l.login_os,
                    l.login_device_type,
                    l.login_is_success,
                    l.login_fail_reason
                }).ToList();

                return Ok(new { success = true, data, totalCount = result.TotalCount, page, pageSize, totalPages = result.TotalPages, sortCol, sortDir });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "An error occurred." });
            }
        }
    }
}
