using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models.RPA_CS;
using SCS_Portal.Services.RPA_CS;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers.Api
{
    public class RpaSoRequest
    {
        public string? rpa_so_name { get; set; }
        public bool? rpa_so_is_success { get; set; }
        public string? rpa_so_error_log { get; set; }
        public string? rpa_so_po_number { get; set; }
        public string? rpa_so_customer_shortname { get; set; }
        public string? rpa_so_file_name { get; set; }
    }

    [Route("api/rpa-cs")]
    [ApiController]
    [ServiceFilter(typeof(ApiKeyAuthFilter))]
    public class RPACSApiController : BaseController
    {
        private readonly IDataTableService _dataTableService;
        private readonly IRpaCSPromptService _promptService;

        public RPACSApiController(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext, IConfiguration config, IDataTableService dataTableService, IRpaCSPromptService promptService)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
            _promptService = promptService;
        }

        // GET api/rpa-cs/prompt?customerShortname=ABC&docType=PO
        // Returns the active prompt for the RPA/n8n consumer.
        [HttpGet("prompt")]
        public IActionResult GetActivePrompt([FromQuery] string customerShortname, [FromQuery] string docType)
        {
            if (string.IsNullOrWhiteSpace(customerShortname) || string.IsNullOrWhiteSpace(docType))
                return BadRequest(new { success = false, message = "customerShortname and docType are required." });

            var record = _promptService.GetActivePrompt(customerShortname.Trim(), docType.Trim());
            if (record == null)
                return NotFound(new { success = false, message = $"No active prompt found for {customerShortname} / {docType}." });

            return Ok(new
            {
                success = true,
                record.rpa_cs_prompt_id,
                record.rpa_cs_prompt_customer_shortname,
                record.rpa_cs_prompt_doc_type,
                record.rpa_cs_prompt
            });
        }

        // POST api/rpa-cs/sale-order
        [HttpPost("sale-order")]
        public async Task<IActionResult> InsertRpaSO([FromBody] RpaSoRequest req)
        {
            if (req == null)
                return BadRequest(new { success = false, message = "No payload provided." });

            var record = new TrnRpaSoModel
            {
                rpa_so_name = req.rpa_so_name,
                rpa_so_is_success = req.rpa_so_is_success,
                rpa_so_error_log = req.rpa_so_error_log,
                rpa_so_po_number = req.rpa_so_po_number,
                rpa_so_customer_shortname = req.rpa_so_customer_shortname,
                rpa_so_file_name = req.rpa_so_file_name,
                created_by = "n8n",
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.TrnRpaSO.Add(record);
            await _s1context.SaveChangesAsync();

            return Ok(new { success = true, rpa_so_id = record.rpa_so_id });
        }

        // GET api/rpa-cs/sale-order/{id}
        [HttpGet("sale-order/{id}")]
        public async Task<IActionResult> GetRpaSO(int id)
        {
            var record = await _s1context.TrnRpaSO.FindAsync(id);
            if (record == null)
                return NotFound(new { success = false, message = $"rpa_so_id {id} not found." });

            return Ok(record);
        }
    }
}
