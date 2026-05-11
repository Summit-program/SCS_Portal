using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Services.Odoo.InvoiceReport;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/odoo")]
    [ApiController]
    public class OdooApiController : ControllerBase
    {
        private readonly IInvoiceReportService _invoiceReportService;

        public OdooApiController(IInvoiceReportService invoiceReportService)
        {
            _invoiceReportService = invoiceReportService;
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
    }
}