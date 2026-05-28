using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;
using SCS_Portal.Services.StockCount.StockCountFG;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/stockcount")]
    [ApiController]
    public class StockCountFGApiController : BaseController
    {
        private readonly IStockCountFGService _service;

        public StockCountFGApiController(
            ApplicationDBContext tigercontext,
            IConfiguration config,
            S1DigitalizeDBContext s1context,
            IStockCountFGService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        [HttpGet("datatable")]
        public IActionResult Datatable([FromQuery] StockCountFGDatatableParams p) => Json(_service.GetDatatable(p));

        [HttpGet("odoo-product")]
        public async Task<IActionResult> GetOdooProduct(string code)
        {
            var (success, partName, message) = await _service.GetOdooProductAsync(code);
            if (success) return Json(new { success = true, part_name = partName });
            return Json(new { success = false, message });
        }
    }
}
