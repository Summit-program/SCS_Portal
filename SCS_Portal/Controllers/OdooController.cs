using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Services.Odoo.DailyDeliveryReport;

namespace SCS_Portal.Controllers
{
    public class OdooController : BaseController
    {
        private readonly IDailyDeliveryReportService _dailyDeliveryReport;

        public OdooController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IDailyDeliveryReportService dailyDeliveryReport)
            : base(config, tigercontext, s1context)
        {
            _dailyDeliveryReport = dailyDeliveryReport;
        }

        public IActionResult InvoiceViewer()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            ViewBag.CanAccounting = HasPermission("Odoo.Accounting");
            return View();
        }

        public IActionResult DailyDeliveryReport()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View(); // rows load via /api/odoo/daily-delivery after the page renders
        }

        [HttpPost]
        public IActionResult DailyDeliveryReportExport([FromBody] List<DailyDeliveryRow> rows)
        {
            var (bytes, fileName) = _dailyDeliveryReport.BuildExcel(rows);
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
    }
}
