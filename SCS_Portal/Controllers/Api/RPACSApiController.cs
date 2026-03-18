using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Filters;
using SCS_Portal.Models.RPA_CS;
using System.Text.Json;

namespace SCS_Portal.Controllers.Api
{
    public class SaleOrderPayloadRequest
    {
        public string payload { get; set; } = string.Empty;
        public string? ai_message { get; set; }
    }

    public class UpdateSaleOrderRequest
    {
        public int sale_order_id { get; set; }
        public int? sale_order_odoo_id { get; set; }
        public string? sale_order_name { get; set; }
        public string? sale_order_partner_name { get; set; }
        public string? sale_order_payment_term { get; set; }
        public List<UpdateSaleOrderLineRequest> lines { get; set; } = new();
    }

    public class UpdateSaleOrderLineRequest
    {
        public int odoo_line_id { get; set; }
        public int product_id { get; set; }
        public int? product_template_id { get; set; }
        public string? product_template_name { get; set; }
        public string? uom { get; set; }
        public decimal? tax { get; set; }
        public decimal? subtotal { get; set; }
        public decimal? total { get; set; }
    }

    [Route("api/rpa-cs")]
    [ApiController]
    [ServiceFilter(typeof(ApiKeyAuthFilter))]
    public class RPACSApiController : BaseController
    {
        public RPACSApiController(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext, IConfiguration config)
            : base(config, tigercontext, s1context)
        {
        }

        // POST api/rpa-cs/sale-order
        [HttpPost("sale-order")]
        public async Task<IActionResult> InsertSaleOrder([FromBody] List<SaleOrderPayloadRequest> reqs)
        {
            if (reqs == null || reqs.Count == 0)
                return BadRequest(new { success = false, message = "No payload provided." });

            var req = reqs[0];
            if (string.IsNullOrWhiteSpace(req.payload))
                return BadRequest(new { success = false, message = "Payload is required." });

            using var doc = JsonDocument.Parse(req.payload);
            var orderData = doc.RootElement
                .GetProperty("params")
                .GetProperty("args")[0];

            // Parse date
            DateOnly? orderDate = null;
            if (orderData.TryGetProperty("date_order", out var dateEl) && dateEl.ValueKind == JsonValueKind.String)
                if (DateTime.TryParse(dateEl.GetString(), out var dt))
                    orderDate = DateOnly.FromDateTime(dt);

            var order = new TrnSaleOrderModel
            {
                sale_order_po_number       = GetString(orderData, "client_order_ref"),
                sale_order_date            = orderDate,
                sale_order_partner_id      = GetInt(orderData, "partner_id"),
                sale_order_pricelist_id    = GetInt(orderData, "pricelist_id"),
                sale_order_payment_term_id = GetInt(orderData, "payment_term_id"),
                sale_order_status          = string.IsNullOrEmpty(req.ai_message) ? "pending" : "failed",
                sale_order_ai_message      = req.ai_message,
                created_by                 = "n8n",
                created_date               = DateTimeHelper.NowUnspecified
            };

            _s1context.TrnSaleOrder.Add(order);
            await _s1context.SaveChangesAsync(); // need sale_order_id before inserting lines

            if (orderData.TryGetProperty("order_line", out var linesEl) && linesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var lineArr in linesEl.EnumerateArray())
                {
                    if (lineArr.ValueKind != JsonValueKind.Array || lineArr.GetArrayLength() < 3) continue;
                    var lineData = lineArr[2];
                    if (lineData.ValueKind != JsonValueKind.Object) continue;

                    // tax_id: [[6, 0, [58]]] → extract first tax id
                    int? taxId = null;
                    if (lineData.TryGetProperty("tax_id", out var taxEl) && taxEl.ValueKind == JsonValueKind.Array)
                        foreach (var taxTuple in taxEl.EnumerateArray())
                            if (taxTuple.ValueKind == JsonValueKind.Array && taxTuple.GetArrayLength() >= 3)
                            {
                                var taxIds = taxTuple[2];
                                if (taxIds.ValueKind == JsonValueKind.Array && taxIds.GetArrayLength() > 0)
                                    taxId = taxIds[0].GetInt32();
                                break;
                            }

                    _s1context.TrnSaleOrderLine.Add(new TrnSaleOrderLineModel
                    {
                        sale_order_id                = order.sale_order_id,
                        sale_order_line_product_id   = GetInt(lineData, "product_id"),
                        sale_order_line_product_name = GetString(lineData, "name"),
                        sale_order_line_part_number  = GetString(lineData, "part_number"),
                        sale_order_line_qty          = GetDecimal(lineData, "product_uom_qty"),
                        sale_order_line_uom_id       = GetInt(lineData, "product_uom"),
                        sale_order_line_unit_price   = GetDecimal(lineData, "price_unit"),
                        sale_order_line_discount     = GetDecimal(lineData, "discount"),
                        sale_order_line_tax_id       = taxId,
                        created_by                   = "n8n",
                        created_date                 = DateTimeHelper.NowUnspecified
                    });
                }

                await _s1context.SaveChangesAsync();
            }

            return Ok(new { success = true, sale_order_id = order.sale_order_id });
        }

        // PUT api/rpa-cs/sale-order
        [HttpPost("sale-order/update")]
        public async Task<IActionResult> UpdateSaleOrder([FromBody] List<UpdateSaleOrderRequest> reqs)
        {
            var req = reqs[0];
            var order = await _s1context.TrnSaleOrder.FindAsync(req.sale_order_id);
            if (order == null)
                return NotFound(new { success = false, message = $"sale_order_id {req.sale_order_id} not found." });
            order.sale_order_odoo_id      = req.sale_order_odoo_id;
            order.sale_order_name         = req.sale_order_name;
            order.sale_order_partner_name = req.sale_order_partner_name;
            order.sale_order_payment_term = req.sale_order_payment_term;
            order.sale_order_status       = "success";
            order.modified_by             = "n8n";
            order.modified_date           = DateTimeHelper.NowUnspecified;

            var lines = _s1context.TrnSaleOrderLine
                .Where(l => l.sale_order_id == order.sale_order_id)
                .ToList();

            foreach (var lineUpdate in req.lines)
            {
                var line = lines.FirstOrDefault(l => l.sale_order_line_product_id == lineUpdate.product_id);
                if (line == null) continue;

                line.sale_order_line_odoo_id               = lineUpdate.odoo_line_id;
                line.sale_order_line_product_template_id   = lineUpdate.product_template_id;
                line.sale_order_line_product_template_name = lineUpdate.product_template_name;
                line.sale_order_line_uom                   = lineUpdate.uom;
                line.sale_order_line_tax                   = lineUpdate.tax;
                line.sale_order_line_subtotal              = lineUpdate.subtotal;
                line.sale_order_line_total                 = lineUpdate.total;
                line.modified_by                           = "n8n";
                line.modified_date                         = DateTimeHelper.NowUnspecified;
            }

            await _s1context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        private static string? GetString(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static int? GetInt(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;

        private static decimal? GetDecimal(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) ? d : null;
    }

}
