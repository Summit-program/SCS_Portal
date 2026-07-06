using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Services.BudgetControl;
using SCS_Portal.Services.Odoo.DailyDeliveryReport;
using SCS_Portal.Services.Odoo.InvoiceReport;
using static Azure.Core.HttpHeader;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/odoo")]
    [ApiController]
    public class OdooApiController : ControllerBase
    {
        private readonly IInvoiceReportService _invoiceReportService;
        private readonly IDailyDeliveryReportService _dailyDeliveryReport;
        private readonly IGlAccountService _glAccountService;
        private readonly IBudgetControlService _budgetControlService;

        public OdooApiController(IInvoiceReportService invoiceReportService, IDailyDeliveryReportService dailyDeliveryReport, IGlAccountService glAccountService, IBudgetControlService budgetControlService)
        {
            _invoiceReportService = invoiceReportService;
            _dailyDeliveryReport = dailyDeliveryReport;
            _glAccountService = glAccountService;
            _budgetControlService = budgetControlService;
        }

        [HttpGet("daily-delivery")]
        public async Task<IActionResult> GetDailyDelivery(
            [FromQuery] string? maxDate = null,
            [FromQuery] string? status = null,
            [FromQuery] string? customer = null,
            [FromQuery] string? custPart = null,
            [FromQuery] string? scsPart = null,
            [FromQuery] string? scsCode = null,
            [FromQuery] int? scanMonths = null)
        {
            try
            {
                return Ok(await _dailyDeliveryReport.GetReportAsync(maxDate, status, customer, custPart, scsPart, scsCode, scanMonths));
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("invoices")]
        public async Task<IActionResult> GetInvoices(
            [FromQuery] string? soName = null,
            [FromQuery] string? customer = null,
            [FromQuery] string? product = null,
            [FromQuery] string? invoice = null,
            [FromQuery] string? invDeliveryFrom = null,
            [FromQuery] string? invDeliveryTo = null,
            [FromQuery] string? soDeliveryFrom = null,
            [FromQuery] string? soDeliveryTo = null,
            [FromQuery] string? invShippingFrom = null,
            [FromQuery] string? invShippingTo = null)
        {
            try
            {
                var result = await _invoiceReportService.GetInvoicesAsync(new OdooInvoiceQuery
                {
                    SoName = soName,
                    Customer = customer,
                    Product = product,
                    Invoice = invoice,
                    InvDeliveryFrom = invDeliveryFrom,
                    InvDeliveryTo = invDeliveryTo,
                    SoDeliveryFrom = soDeliveryFrom,
                    SoDeliveryTo = soDeliveryTo,
                    InvShippingFrom = invShippingFrom,
                    InvShippingTo = invShippingTo
                });
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        // ── Budget Control ────────────────────────────────────────────────────

        // GET api/odoo/account-name?code=62600
        [HttpGet("account-names")]
        public async Task<IActionResult> GetAccountNames([FromQuery] List<string> codes)
        {
            try
            {
                var result = await _glAccountService.GetAccountNamesAsync(codes);

                var response = result.ToDictionary(
                    x => x.Key,
                    x => new
                    {
                        name = x.Value.name,
                        nameTh = x.Value.nameTh

                    }
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                Console.WriteLine("GetAccountNames error: " + ex.Message);

                var fallback = codes
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct()
                    .ToDictionary(
                        code => code,
                        code => new
                        {
                            name = code,
                            nameTh = ""
                        }
                    );

                return Ok(fallback);
            }
        }

        [HttpPost("expense-actual-preview")]
        public async Task<IActionResult> PreviewExpenseActual([FromBody] ExpenseActualPreviewRequest request)
        {
            try
            {
                if (request == null || request.Year <= 0 || request.Month <= 0 || request.Month > 12)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Invalid year or month."
                    });
                }

                var rows = await _budgetControlService.PreviewExpenseActualAsync(request.Year, request.Month);

                return Ok(new
                {
                    success = true,
                    year = request.Year,
                    month = request.Month,
                    rows
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }
        public class ExpenseActualPreviewRequest
        {
            public int Year { get; set; }
            public int Month { get; set; }
        }
    }
};
