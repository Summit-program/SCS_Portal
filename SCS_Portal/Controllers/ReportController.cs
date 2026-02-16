using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Helpers;
using SCS_Portal.Services.CarReport;

namespace SCS_Portal.Controllers
{
    public class ReportController : BaseController
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ICarReportService _carReportService;

        public ReportController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, ICarReportService carReportService) : base(config, tigercontext, s1context)
        {
            _tigercontext = tigercontext;
            _config = config;
            _s1context = s1context;
            _carReportService = carReportService;
        }

        [GAOnly]
        public IActionResult CarReport()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.Reports = "active";
            ViewBag.carReport = "active";
            ViewBag.Cars = _s1context.MasCar.ToList();
            ViewBag.Depts = _tigercontext.PNM_Dept.ToList();

            return View();
        }

        public IActionResult ScrapReport()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            ViewBag.Reports = "active";
            ViewBag.scrapReport = "active";

            return View();
        }

        [GAOnly]
        [HttpGet]
        public IActionResult GetCarReportData(DateTime from, DateTime to, int? carId, string? groupCode)
        {
            try
            {
                var result = _carReportService.GetReportData(from, to, carId, groupCode);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message });
            }
        }

        [GAOnly]
        [HttpGet]
        public IActionResult ExportCarReport(DateTime from, DateTime to, int? carId, string? groupCode)
        {
            var data = _carReportService.GetReportData(from, to, carId, groupCode);

            var bytes = ExcelExportHelper.Generate("Car Report",
                new ExcelSheetConfig<UsageStatsDto>
                {
                    SheetName = "Usage Summary",
                    Data = new List<UsageStatsDto> { data.UsageStats }
                },
                new ExcelSheetConfig<DepartmentStatDto>
                {
                    SheetName = "Department Usage",
                    Data = data.DepartmentStats
                },
                new ExcelSheetConfig<MileageStatDto>
                {
                    SheetName = "Mileage",
                    Data = data.MileageStats
                },
                new ExcelSheetConfig<RecentBookingDto>
                {
                    SheetName = "Bookings",
                    Data = data.RecentBookings
                },
                new ExcelSheetConfig<CarStatusDto>
                {
                    SheetName = "Car Status",
                    Data = data.CarStatuses
                }
            );

            var fileName = $"CarReport_{from:dd-MM-yyyy}_{to:dd-MM-yyyy}.xlsx";
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
    }
}
