using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Services.CarBooking;
using SCS_Portal.Services.Dashboard;
using SCS_Portal.Services.SharedServices;

namespace SCS_Portal.Controllers
{
    public class DashboardController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IDashboardService _dashboardService;

        public DashboardController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IDashboardService dashboardService) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
            _dashboardService = dashboardService;
        }

        public async Task<IActionResult> MeetingRoomAndCarDashboard(string? id, int period = 30, string? from = null, string? to = null)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            DateTime? fromDate = DateTime.TryParse(from, out var f) ? f : null;
            DateTime? toDate = DateTime.TryParse(to, out var t) ? t : null;

            var model = await _dashboardService.GetDashboardAsync(period, fromDate, toDate);
            return View(model);
        }
    }
}
