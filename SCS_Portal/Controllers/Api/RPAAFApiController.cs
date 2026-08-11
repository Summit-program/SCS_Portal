using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models.RPA_AF;

namespace SCS_Portal.Controllers.Api
{
    public class RpaAfRequest
    {
        public string? rpa_af_filename { get; set; }
        public string? rpa_af_invoice_no { get; set; }
        public string? rpa_af_po_no { get; set; }
        public string? rpa_af_status { get; set; }
        public string? rpa_af_reason { get; set; }
    }

    [Route("api/rpa-af")]
    [ApiController]
    [ServiceFilter(typeof(ApiKeyAuthFilter))]
    public class RPAAFApiController : BaseController
    {
        public RPAAFApiController(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext, IConfiguration config)
            : base(config, tigercontext, s1context)
        {
        }

        // POST api/rpa-af/log
        [HttpPost("log")]
        public async Task<IActionResult> InsertRpaAF([FromBody] RpaAfRequest req)
        {
            if (req == null)
                return BadRequest(new { success = false, message = "No payload provided." });

            var record = new TrnRpaAFModel
            {
                rpa_af_filename = req.rpa_af_filename,
                rpa_af_invoice_no = req.rpa_af_invoice_no,
                rpa_af_po_no = req.rpa_af_po_no,
                rpa_af_status = req.rpa_af_status,
                rpa_af_reason = req.rpa_af_reason,
                created_by = "n8n",
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.TrnRpaAF.Add(record);
            await _s1context.SaveChangesAsync();

            return Ok(new { success = true, rpa_af_id = record.rpa_af_id });
        }

        // GET api/rpa-af/log/{id}
        [HttpGet("log/{id}")]
        public async Task<IActionResult> GetRpaAF(int id)
        {
            var record = await _s1context.TrnRpaAF.FindAsync(id);
            if (record == null)
                return NotFound(new { success = false, message = $"rpa_af_id {id} not found." });

            return Ok(record);
        }
    }
}
