using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Services.Odoo.InvoiceReport;
using SCS_Portal.Services.Odoo.DailyDeliveryReport;
using SCS_Portal.Services.BudgetControl;
using SCS_Portal.Services.BudgetControl.GlAccount;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/odoo")]
    [ApiController]
    public class OdooApiController : ControllerBase
    {
        private readonly IInvoiceReportService _invoiceReportService;
        private readonly IDailyDeliveryReportService _dailyDeliveryReport;
        private readonly IGlAccountService _glAccountService;

        public OdooApiController(IInvoiceReportService invoiceReportService, IDailyDeliveryReportService dailyDeliveryReport, IGlAccountService glAccountService)
        {
            _invoiceReportService = invoiceReportService;
            _dailyDeliveryReport = dailyDeliveryReport;
            _glAccountService = glAccountService;
        }

        [HttpGet("daily-delivery")]
        public async Task<IActionResult> GetDailyDelivery(
            [FromQuery] string? maxDate = null,
            [FromQuery] string? status = null,
            [FromQuery] string? customer = null,
            [FromQuery] string? custPart = null,
            [FromQuery] string? scsPart = null,
            [FromQuery] string? scsCode = null,
            [FromQuery] int? scanMonths = null,
            [FromQuery] string? diff = null)
        {
            try
            {
                return Ok(await _dailyDeliveryReport.GetReportAsync(maxDate, status, customer, custPart, scsPart, scsCode, scanMonths, diff));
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

        [HttpGet("account-name")]
        public async Task<IActionResult> GetAccountName([FromQuery] string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return BadRequest(new { success = false, message = "code is required" });
            try
            {
                var (name, nameTh) = await _glAccountService.GetAccountNameAsync(code);
                return Ok(new { name, nameTh });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        // GET api/odoo/account-names
        [HttpGet("account-names")]
        public async Task<IActionResult> GetAccountNames([FromQuery] List<string> codes)
        {
            var dict = await _glAccountService.GetAccountNamesAsync(codes);
            return Ok(dict.ToDictionary(
                x => x.Key,
                x => new { name = x.Value.name, nameTh = x.Value.nameTh }
            ));
        }
    }
}