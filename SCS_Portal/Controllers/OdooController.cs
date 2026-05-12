using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;

namespace SCS_Portal.Controllers
{
    public class OdooController : BaseController
    {
        public OdooController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context)
            : base(config, tigercontext, s1context) { }

        public IActionResult InvoiceViewer()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            //ViewBag.CanAccounting = HasPermission("Odoo.Accounting");
            return View();
        }
    }
}
