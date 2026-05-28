using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Data;
using SCS_Portal.Services.StockCount.StockCountWip;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/stockcountwip")]
    [ApiController]
    public class StockCountWipApiController : BaseController
    {
        private readonly IStockCountWipService _service;

        public StockCountWipApiController(
            ApplicationDBContext tigercontext,
            IConfiguration config,
            S1DigitalizeDBContext s1context,
            IStockCountWipService service)
            : base(config, tigercontext, s1context)
        {
            _service = service;
        }

        [HttpGet("datatable")]
        public IActionResult Datatable([FromQuery] StockCountWipDatatableParams p) => Json(_service.GetDatatable(p));
    }
}
