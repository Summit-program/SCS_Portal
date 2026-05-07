using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace SCS_Portal.Controllers.Api
{
    // ── Response DTOs ─────────────────────────────────────────────────────────

    public class OdooInvoiceLineDto
    {
        public string  ProductName { get; set; } = "";
        public string  ScsPartName { get; set; } = "";
        public decimal Quantity    { get; set; }
        public string  Uom         { get; set; } = "";
        public decimal UnitPrice   { get; set; }
        public decimal LineAmount  { get; set; }
    }

    public class OdooInvoiceDto
    {
        public int     Id             { get; set; }
        public string  Name           { get; set; } = "";
        public string  Ref            { get; set; } = "";
        public string  InvoiceDate    { get; set; } = "";
        public string  InvoiceDateDue { get; set; } = "";
        public string  State          { get; set; } = "";
        public string  PaymentState   { get; set; } = "";
        public decimal AmountTotal    { get; set; }
        public string  Currency       { get; set; } = "";
        public string  CommitmentDate { get; set; } = "";
        public List<OdooInvoiceLineDto> Lines { get; set; } = new();
    }

    public class OdooSaleOrderDto
    {
        public int    Id                { get; set; }
        public string Name              { get; set; } = "";
        public string SoDate            { get; set; } = "";
        public string CustomerShortName { get; set; } = "";
        public string CustomerRef       { get; set; } = "";
        public string ShippingAddress   { get; set; } = "";
        public string NoteForPicking   { get; set; } = "";
        public List<OdooInvoiceDto> Invoices { get; set; } = new();
    }

    public class OdooInvoicesResponseDto
    {
        public int SoCount        { get; set; }
        public int SoWithInvoices { get; set; }
        public int TotalInvoices  { get; set; }
        public List<OdooSaleOrderDto> SaleOrders { get; set; } = new();
    }

    // ── Controller ────────────────────────────────────────────────────────────

    [Route("api/odoo")]
    [ApiController]
    public class OdooApiController : ControllerBase
    {
        private readonly IHttpClientFactory _http;
        private readonly IConfiguration     _config;

        public OdooApiController(IHttpClientFactory http, IConfiguration config)
        {
            _http   = http;
            _config = config;
        }

        // GET api/odoo/invoices
        [HttpGet("invoices")]
        public async Task<IActionResult> GetInvoices()
        {
            var baseUrl = _config["Odoo:BaseUrl"]!.TrimEnd('/');
            var db      = _config["Odoo:Db"]!;
            var login   = _config["Odoo:Username"]!;
            var pass    = _config["Odoo:Password"]!;

            var client = _http.CreateClient("Odoo");

            try
            {
                // 1. Authenticate → get session_id
                var (_, sessionId) = await AuthenticateAsync(client, baseUrl, db, login, pass);

                // 2. Fetch all non-cancelled sale orders
                var soJson = await SearchReadAsync(client, baseUrl, sessionId,
                    model:  "sale.order",
                    domain: new[] { new object?[] { "state", "!=", "cancel" } },
                    fields: new[] { "name", "invoice_ids", "date_order", "partner_id", "partner_shipping_id", "note_for_picking" });

                // Parse SO list — keep only those with invoices
                var soMap     = new Dictionary<int, SaleOrderEntry>();
                var allInvIds = new List<int>();

                foreach (var so in soJson.EnumerateArray())
                {
                    var invIds = so.GetProperty("invoice_ids")
                        .EnumerateArray().Select(x => x.GetInt32()).ToList();
                    if (invIds.Count == 0) continue;

                    var soId      = so.GetProperty("id").GetInt32();
                    var partnerEl = so.GetProperty("partner_id");
                    var partnerId = partnerEl.ValueKind == JsonValueKind.Array
                        ? partnerEl[0].GetInt32() : (int?)null;
                    var shipEl    = so.GetProperty("partner_shipping_id");
                    var shipAddr  = shipEl.ValueKind == JsonValueKind.Array ? shipEl[1].GetString() ?? "" : "";

                    soMap[soId] = new SaleOrderEntry
                    {
                        Id              = soId,
                        Name            = Str(so, "name"),
                        SoDate          = Date(Str(so, "date_order")),
                        InvIds          = invIds,
                        PartnerId       = partnerId,
                        ShippingAddress = shipAddr,
                        NoteForPicking  = Str(so, "note_for_picking")
                    };
                    allInvIds.AddRange(invIds);
                }

                if (allInvIds.Count == 0)
                    return Ok(new OdooInvoicesResponseDto { SoCount = soJson.GetArrayLength() });

                var partnerIds = soMap.Values
                    .Select(s => s.PartnerId).OfType<int>()
                    .Distinct().ToList();

                // 3. Parallel: invoices + invoice lines + partners
                var invoicesTask = SearchReadAsync(client, baseUrl, sessionId,
                    model:  "account.move",
                    domain: new object?[][]
                    {
                        new object?[] { "id",    "in",  allInvIds },
                        new object?[] { "state", "!=",  "cancel"  }
                    },
                    fields: new[] { "name", "ref", "invoice_date", "invoice_date_due",
                                    "state", "payment_state", "amount_total", "currency_id" });

                var linesTask = SearchReadAsync(client, baseUrl, sessionId,
                    model:  "account.move.line",
                    domain: new object?[][]
                    {
                        new object?[] { "move_id",      "in",  allInvIds },
                        new object?[] { "display_type", "=",   "product" },
                        new object?[] { "product_id",   "!=",  false     }
                    },
                    fields: new[] { "move_id", "product_id", "quantity",
                                    "product_uom_id", "sale_line_ids", "price_unit", "price_subtotal" });

                // Partners fetch can run in parallel (partnerIds known from step 2)
                var partnersTask = partnerIds.Count > 0
                    ? SearchReadAsync(client, baseUrl, sessionId,
                        model:  "res.partner",
                        domain: new[] { new object?[] { "id", "in", partnerIds } },
                        fields: new[] { "Customer_shortname", "ref" })
                    : Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());

                await Task.WhenAll(invoicesTask, linesTask, partnersTask);

                var invoicesJson = await invoicesTask;
                var linesJson    = await linesTask;
                var partnersJson = await partnersTask;

                // Parse invoice lines → raw intermediary (ScsPartName filled in after SO line fetch)
                var invRawLines   = new Dictionary<int, List<RawInvoiceLine>>();
                var saleLineToInv = new Dictionary<int, int>();

                foreach (var line in linesJson.EnumerateArray())
                {
                    var moveId = line.GetProperty("move_id")[0].GetInt32();
                    var prodEl = line.GetProperty("product_id");
                    var uomEl  = line.GetProperty("product_uom_id");
                    var slIds  = line.GetProperty("sale_line_ids")
                        .EnumerateArray().Select(x => x.GetInt32()).ToList();

                    if (!invRawLines.ContainsKey(moveId)) invRawLines[moveId] = new();
                    invRawLines[moveId].Add(new RawInvoiceLine
                    {
                        ProductName  = prodEl.ValueKind == JsonValueKind.Array ? prodEl[1].GetString() ?? "" : "",
                        Quantity     = line.GetProperty("quantity").GetDecimal(),
                        Uom          = uomEl.ValueKind  == JsonValueKind.Array ? uomEl[1].GetString()  ?? "" : "",
                        UnitPrice    = line.TryGetProperty("price_unit",    out var pu) && pu.ValueKind == JsonValueKind.Number ? pu.GetDecimal() : 0m,
                        LineAmount   = line.TryGetProperty("price_subtotal", out var ps) && ps.ValueKind == JsonValueKind.Number ? ps.GetDecimal() : 0m,
                        SaleLineIds  = slIds
                    });

                    foreach (var slId in slIds)
                        saleLineToInv.TryAdd(slId, moveId);
                }

                // Parse partner shortnames
                var partnerMap = new Dictionary<int, (string ShortName, string Ref)>();
                foreach (var p in partnersJson.EnumerateArray())
                {
                    partnerMap[p.GetProperty("id").GetInt32()] = (
                        p.TryGetProperty("Customer_shortname", out var sn) && sn.ValueKind == JsonValueKind.String
                            ? sn.GetString() ?? "—" : "—",
                        p.TryGetProperty("ref", out var r) && r.ValueKind == JsonValueKind.String
                            ? r.GetString() ?? "—" : "—"
                    );
                }

                // 4. Fetch commitment_date + product_id from sale.order.line
                var invCommitDates  = new Dictionary<int, string>();
                var saleLineProduct = new Dictionary<int, string>(); // slId → product name from SO line
                var saleLineIds     = saleLineToInv.Keys.ToList();
                if (saleLineIds.Count > 0)
                {
                    var soLinesJson = await ReadAsync(client, baseUrl, sessionId,
                        model:  "sale.order.line",
                        ids:    saleLineIds,
                        fields: new[] { "commitment_date", "scs_part_product" });

                    foreach (var sl in soLinesJson.EnumerateArray())
                    {
                        var slId = sl.GetProperty("id").GetInt32();

                        if (saleLineToInv.TryGetValue(slId, out var mid))
                        {
                            var d = sl.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String
                                ? Date(cd.GetString() ?? "") : "";
                            if (!string.IsNullOrEmpty(d)) invCommitDates.TryAdd(mid, d);
                        }

                        var slProd = sl.GetProperty("scs_part_product");
                        if (slProd.ValueKind == JsonValueKind.Array)
                            saleLineProduct[slId] = slProd[1].GetString() ?? "";
                    }
                }

                // Build invProducts DTOs now that saleLineProduct is populated
                var invProducts = invRawLines.ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value.Select(raw => new OdooInvoiceLineDto
                    {
                        ProductName = raw.ProductName,
                        ScsPartName = raw.SaleLineIds
                            .Select(id => saleLineProduct.GetValueOrDefault(id, ""))
                            .FirstOrDefault(n => n.Length > 0) ?? "",
                        Quantity   = raw.Quantity,
                        Uom        = raw.Uom,
                        UnitPrice  = raw.UnitPrice,
                        LineAmount = raw.LineAmount
                    }).ToList()
                );

                // 5. Invoice lookup map
                var invMap = new Dictionary<int, JsonElement>();
                foreach (var inv in invoicesJson.EnumerateArray())
                    invMap[inv.GetProperty("id").GetInt32()] = inv;

                // 6. Assemble response
                var groups = soMap.Values.Select(so =>
                {
                    var (shortName, custRef) = so.PartnerId.HasValue && partnerMap.TryGetValue(so.PartnerId.Value, out var pm)
                        ? pm : ("—", "—");

                    return new OdooSaleOrderDto
                    {
                        Id                = so.Id,
                        Name              = so.Name,
                        SoDate            = so.SoDate,
                        CustomerShortName = shortName,
                        CustomerRef       = custRef,
                        ShippingAddress   = so.ShippingAddress,
                        NoteForPicking    = so.NoteForPicking,
                        Invoices          = so.InvIds
                            .Where(invId => invMap.ContainsKey(invId))
                            .Select(invId =>
                            {
                                var inv = invMap[invId];
                                var ci  = inv.GetProperty("currency_id");
                                return new OdooInvoiceDto
                                {
                                    Id             = invId,
                                    Name           = Str(inv, "name"),
                                    Ref            = Str(inv, "ref"),
                                    InvoiceDate    = Str(inv, "invoice_date"),
                                    InvoiceDateDue = Str(inv, "invoice_date_due"),
                                    State          = Str(inv, "state"),
                                    PaymentState   = Str(inv, "payment_state"),
                                    AmountTotal    = inv.TryGetProperty("amount_total", out var at) && at.ValueKind == JsonValueKind.Number ? at.GetDecimal() : 0m,
                                    Currency       = ci.ValueKind == JsonValueKind.Array ? ci[1].GetString() ?? "" : "",
                                    CommitmentDate = invCommitDates.GetValueOrDefault(invId, ""),
                                    Lines          = invProducts.GetValueOrDefault(invId, new())
                                };
                            }).ToList()
                    };
                }).ToList();

                return Ok(new OdooInvoicesResponseDto
                {
                    SoCount        = soJson.GetArrayLength(),
                    SoWithInvoices = soMap.Count,
                    TotalInvoices  = allInvIds.Count,
                    SaleOrders     = groups
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        // ── Odoo JSON-RPC helpers ─────────────────────────────────────────────

        private static async Task<(int Uid, string? SessionId)> AuthenticateAsync(
            HttpClient client, string baseUrl, string db, string login, string password)
        {
            var root = await PostRpcAsync(client, $"{baseUrl}/web/session/authenticate",
                new { jsonrpc = "2.0", method = "call", id = 1,
                      @params = new { db, login, password } });

            var result = root.GetProperty("result");
            if (!result.TryGetProperty("uid", out var uid) || uid.ValueKind == JsonValueKind.Null)
                throw new InvalidOperationException("Odoo authentication failed. Check credentials in appsettings.");

            var sessionId = result.TryGetProperty("session_id", out var si) && si.ValueKind == JsonValueKind.String
                ? si.GetString() : null;

            return (uid.GetInt32(), sessionId);
        }

        // search_read — domain is array of [field, op, value] tuples
        private static Task<JsonElement> SearchReadAsync(
            HttpClient client, string baseUrl, string? sessionId,
            string model, object?[][] domain, string[] fields)
            => CallKwAsync(client, baseUrl, sessionId, new
            {
                jsonrpc = "2.0", method = "call", id = 1,
                @params = new
                {
                    model, method = "search_read",
                    args   = new object[] { domain },
                    kwargs = new { fields, limit = 0 }
                }
            });

        // read — fetch specific records by ID list
        private static Task<JsonElement> ReadAsync(
            HttpClient client, string baseUrl, string? sessionId,
            string model, List<int> ids, string[] fields)
            => CallKwAsync(client, baseUrl, sessionId, new
            {
                jsonrpc = "2.0", method = "call", id = 1,
                @params = new
                {
                    model, method = "read",
                    args   = new object[] { ids },
                    kwargs = new { fields }
                }
            });

        private static async Task<JsonElement> CallKwAsync(
            HttpClient client, string baseUrl, string? sessionId, object body)
        {
            var root = await PostRpcAsync(client, $"{baseUrl}/web/dataset/call_kw", body, sessionId);
            return root.GetProperty("result");
        }

        private static async Task<JsonElement> PostRpcAsync(
            HttpClient client, string url, object body, string? sessionId = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            if (sessionId != null) req.Headers.TryAddWithoutValidation("X-Openerp-Session-Id", sessionId);

            using var resp = await client.SendAsync(req);
            var text = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(text);

            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                var msg = err.TryGetProperty("data", out var d) && d.TryGetProperty("message", out var m)
                    ? m.GetString()
                    : err.TryGetProperty("message", out var em) ? em.GetString() : "Odoo JSON-RPC error";
                throw new InvalidOperationException(msg ?? "Odoo JSON-RPC error");
            }

            return doc.RootElement.Clone();
        }

        // ── Tiny helpers ──────────────────────────────────────────────────────

        private static string Str(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() ?? "" : "";

        // Safely take "YYYY-MM-DD" from a datetime string
        private static string Date(string s) => s.Length >= 10 ? s[..10] : s;

        private sealed class SaleOrderEntry
        {
            public int       Id        { get; set; }
            public string    Name      { get; set; } = "";
            public string    SoDate    { get; set; } = "";
            public List<int> InvIds    { get; set; } = new();
            public int?      PartnerId { get; set; }
            public string ShippingAddress { get; set; } = "";
        public string NoteForPicking { get; set; } = "";
        }
        private sealed class RawInvoiceLine
        {
            public string ProductName { get; set; } = "";
            public decimal Quantity { get; set; }
            public string Uom { get; set; } = "";
            public decimal UnitPrice { get; set; }
            public decimal LineAmount { get; set; }
            public List<int> SaleLineIds { get; set; } = new();
        }
    }
}
