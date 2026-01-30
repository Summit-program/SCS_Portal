using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Filters;

namespace SCS_Portal.Controllers
{
    public class AdminController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;

        public AdminController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
        }

        [AdminOnly]
        public IActionResult AdminManageCarApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.AdminPanel = "active";
            ViewBag.adminManageCarApproval = "active";

            return View();
        }
    }
}
