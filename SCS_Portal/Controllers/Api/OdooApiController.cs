using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace SCS_Portal.Controllers.Api
{
    // ── Response DTOs ─────────────────────────────────────────────────────────

    public class OdooSoLineDto
    {
        public string  SoName            { get; set; } = "";
        public string  SoDate            { get; set; } = "";
        public string  CustomerShortName { get; set; } = "";
        public string  CustomerRef       { get; set; } = "";
        public string  ShippingAddress   { get; set; } = "";
        public string  NoteForPicking    { get; set; } = "";
        public string  CommitmentDate    { get; set; } = "";
        public string  ProductName       { get; set; } = "";
        public string  ScsPartName       { get; set; } = "";
        public decimal Quantity          { get; set; }
        public string  Uom               { get; set; } = "";
        public decimal UnitPrice         { get; set; }
        public decimal LineAmount        { get; set; }
    }

    public class OdooLineInvoiceDto
    {
        public int     Id             { get; set; }
        public string  Name           { get; set; } = "";
        public string  InvoiceDate    { get; set; } = "";
        public string  InvoiceDateDue { get; set; } = "";
        public string  State          { get; set; } = "";
        public string  PaymentState   { get; set; } = "";
        public decimal AmountTotal    { get; set; }
        public string  Currency       { get; set; } = "";
    }

    public class OdooInvoiceLineDto
    {
        public string  ProductName    { get; set; } = "";
        public string  ScsPartName    { get; set; } = "";
        public decimal Quantity       { get; set; }
        public decimal QtyDelivered   { get; set; }
        public decimal QtyInvoiced    { get; set; }
        public string  CommitmentDate { get; set; } = "";
        public string  Uom            { get; set; } = "";
        public decimal UnitPrice      { get; set; }
        public decimal LineAmount     { get; set; }
        public List<OdooLineInvoiceDto> Invoices { get; set; } = new();
    }

    public class OdooInvoiceDto
    {
        public int     Id              { get; set; }
        public string  Name            { get; set; } = "";
        public string  Ref             { get; set; } = "";
        public string  InvoiceDate     { get; set; } = "";
        public string  InvoiceDateDue  { get; set; } = "";
        public string  State           { get; set; } = "";
        public string  PaymentState    { get; set; } = "";
        public decimal TotalQty        { get; set; }
        public decimal DeliveredQty    { get; set; }
        public decimal AmountUntaxed   { get; set; }
        public decimal AmountTotal     { get; set; }
        public string  Currency        { get; set; } = "";
        public string  CommitmentDate  { get; set; } = "";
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
        public string NoteForPicking    { get; set; } = "";
        public string  DeliveryStatus     { get; set; } = "";
        public string  CalcDeliveryStatus { get; set; } = "";
        public string  InvoiceStatus      { get; set; } = "";
        public decimal TotalOrdered       { get; set; }
        public decimal TotalDelivered     { get; set; }
        public string  CommitmentDate     { get; set; } = "";
        public List<OdooInvoiceLineDto> Lines    { get; set; } = new();
        public List<OdooInvoiceDto>     Invoices { get; set; } = new();
    }

    public class OdooInvoicesResponseDto
    {
        public int    SoCount              { get; set; }
        public int    SoWithInvoices       { get; set; }
        public int    TotalInvoices        { get; set; }
        public int    TotalSoLines         { get; set; }
        public List<OdooSaleOrderDto> SaleOrders { get; set; } = new();
        public List<OdooSoLineDto>    SoLines    { get; set; } = new();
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
        public async Task<IActionResult> GetInvoices(
            [FromQuery] string? invDeliveryFrom = null,
            [FromQuery] string? invDeliveryTo   = null)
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
                    domain: new[] { new object?[] { "state", "=", "sale" } },
                    fields: new[] { "name", "invoice_ids", "date_order", "partner_id",
                                    "partner_shipping_id", "note_for_picking",
                                    "delivery_status", "invoice_status" });

                // soAllMap = ALL non-cancel SOs (for SO Line tab)
                // soMap    = only SOs with invoices (for Invoice / Not Delivered / Partial Delivered tabs)
                var soAllMap  = new Dictionary<int, SaleOrderEntry>();
                var soMap     = new Dictionary<int, SaleOrderEntry>();
                var allInvIds = new List<int>();

                foreach (var so in soJson.EnumerateArray())
                {
                    var soId      = so.GetProperty("id").GetInt32();
                    var invIds    = so.GetProperty("invoice_ids")
                                     .EnumerateArray().Select(x => x.GetInt32()).ToList();
                    var partnerEl = so.GetProperty("partner_id");
                    var partnerId = partnerEl.ValueKind == JsonValueKind.Array
                        ? partnerEl[0].GetInt32() : (int?)null;
                    var shipEl    = so.GetProperty("partner_shipping_id");
                    var shipAddr  = shipEl.ValueKind == JsonValueKind.Array
                        ? shipEl[1].GetString() ?? "" : "";

                    var entry = new SaleOrderEntry
                    {
                        Id              = soId,
                        Name            = Str(so, "name"),
                        SoDate          = Date(Str(so, "date_order")),
                        InvIds          = invIds,
                        PartnerId       = partnerId,
                        ShippingAddress = shipAddr,
                        NoteForPicking  = Str(so, "note_for_picking"),
                        DeliveryStatus  = Str(so, "delivery_status"),
                        InvoiceStatus   = Str(so, "invoice_status")
                    };

                    soAllMap[soId] = entry;

                    if (invIds.Count > 0)
                    {
                        soMap[soId] = entry;
                        allInvIds.AddRange(invIds);
                    }
                }

                var allSoIds   = soAllMap.Keys.ToList();
                var soIds      = soMap.Keys.ToList();
                var partnerIds = soAllMap.Values
                    .Select(s => s.PartnerId).OfType<int>()
                    .Distinct().ToList();

                // 3. Parallel fetches
                var allSoLinesDomain = new List<object?[]>
                {
                    new object?[] { "order_id", "in", allSoIds },
                    new object?[] { "state",    "=",  "sale"   }
                };

                var allSoLinesTask = SearchReadAsync(client, baseUrl, sessionId,
                    model:  "sale.order.line",
                    domain: allSoLinesDomain.ToArray(),
                    fields: new[] { "order_id", "commitment_date",
                                    "product_id", "product_uom_qty", "product_uom",
                                    "price_unit", "scs_part_product" });

                var partnersTask = partnerIds.Count > 0
                    ? SearchReadAsync(client, baseUrl, sessionId,
                        model:  "res.partner",
                        domain: new[] { new object?[] { "id", "in", partnerIds } },
                        fields: new[] { "Customer_shortname", "ref" })
                    : Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());

                // Invoice-related fetches (only if there are invoices)
                Task<JsonElement> invoicesTask;
                Task<JsonElement> soLinesTask;
                Task<JsonElement> invLinesTask;

                if (allInvIds.Count > 0)
                {
                    var invoicesDomain = new List<object?[]>
                    {
                        new object?[] { "id",    "in",  allInvIds },
                        new object?[] { "state", "!=",  "cancel"  }
                    };
                    if (!string.IsNullOrEmpty(invDeliveryFrom)) invoicesDomain.Add(new object?[] { "invoice_date", ">=", invDeliveryFrom });
                    if (!string.IsNullOrEmpty(invDeliveryTo))   invoicesDomain.Add(new object?[] { "invoice_date", "<=", invDeliveryTo });

                    invoicesTask = SearchReadAsync(client, baseUrl, sessionId,
                        model:  "account.move",
                        domain: invoicesDomain.ToArray(),
                        fields: new[] { "name", "ref", "invoice_date", "invoice_date_due",
                                        "state", "payment_state", "amount_untaxed", "amount_total", "currency_id",
                                        "delivery_date" });

                    soLinesTask = SearchReadAsync(client, baseUrl, sessionId,
                        model:  "sale.order.line",
                        domain: new object?[][]
                        {
                            new object?[] { "order_id", "in", soIds  },
                            new object?[] { "state",    "=",  "sale" }
                        },
                        fields: new[] { "order_id", "commitment_date",
                                        "product_id", "product_uom_qty", "product_uom",
                                        "price_unit", "scs_part_product", "qty_delivered", "qty_invoiced" });

                    invLinesTask = SearchReadAsync(client, baseUrl, sessionId,
                        model:  "account.move.line",
                        domain: new object?[][]
                        {
                            new object?[] { "move_id",       "in",  allInvIds },
                            new object?[] { "sale_line_ids", "!=",  false     }
                        },
                        fields: new[] { "move_id", "sale_line_ids", "quantity" });

                }
                else
                {
                    var empty = Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());
                    invoicesTask = empty;
                    soLinesTask  = empty;
                    invLinesTask = empty;
                }

                await Task.WhenAll(allSoLinesTask, partnersTask, invoicesTask, soLinesTask, invLinesTask);

                // Parse partner shortnames
                var partnerMap = new Dictionary<int, (string ShortName, string Ref)>();
                foreach (var p in (await partnersTask).EnumerateArray())
                {
                    partnerMap[p.GetProperty("id").GetInt32()] = (
                        p.TryGetProperty("Customer_shortname", out var sn) && sn.ValueKind == JsonValueKind.String
                            ? sn.GetString() ?? "—" : "—",
                        p.TryGetProperty("ref", out var r) && r.ValueKind == JsonValueKind.String
                            ? r.GetString() ?? "—" : "—"
                    );
                }

                // 4. Assemble flat SO lines (all non-cancel SOs, state = sale)
                var soLinesList = new List<OdooSoLineDto>();
                foreach (var sl in (await allSoLinesTask).EnumerateArray())
                {
                    var orderEl = sl.GetProperty("order_id");
                    if (orderEl.ValueKind != JsonValueKind.Array) continue;
                    var soId = orderEl[0].GetInt32();
                    if (!soAllMap.TryGetValue(soId, out var soEntry)) continue;

                    var commitDate = sl.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String
                        ? Date(cd.GetString() ?? "") : "";
                    var prodEl    = sl.GetProperty("product_id");
                    var uomEl     = sl.GetProperty("product_uom");
                    var scsProd   = sl.GetProperty("scs_part_product");
                    var lineQty   = sl.TryGetProperty("product_uom_qty", out var qty) && qty.ValueKind == JsonValueKind.Number ? qty.GetDecimal() : 0m;
                    var linePrice = sl.TryGetProperty("price_unit",      out var pu)  && pu.ValueKind  == JsonValueKind.Number ? pu.GetDecimal()  : 0m;
                    var (shortName, custRef) = soEntry.PartnerId.HasValue && partnerMap.TryGetValue(soEntry.PartnerId.Value, out var pm)
                        ? pm : ("—", "—");

                    soLinesList.Add(new OdooSoLineDto
                    {
                        SoName            = soEntry.Name,
                        SoDate            = soEntry.SoDate,
                        CustomerShortName = shortName,
                        CustomerRef       = custRef,
                        ShippingAddress   = soEntry.ShippingAddress,
                        NoteForPicking    = soEntry.NoteForPicking,
                        CommitmentDate    = commitDate,
                        ProductName       = prodEl.ValueKind  == JsonValueKind.Array ? prodEl[1].GetString()  ?? "" : "",
                        ScsPartName       = scsProd.ValueKind == JsonValueKind.Array ? scsProd[1].GetString() ?? "" : "",
                        Quantity          = lineQty,
                        Uom               = uomEl.ValueKind   == JsonValueKind.Array ? uomEl[1].GetString()   ?? "" : "",
                        UnitPrice         = linePrice,
                        LineAmount        = lineQty * linePrice
                    });
                }

                // 5. Assemble invoice-related data
                var invoicesJson = await invoicesTask;
                var invMap       = new Dictionary<int, JsonElement>();
                foreach (var inv in invoicesJson.EnumerateArray())
                    invMap[inv.GetProperty("id").GetInt32()] = inv;

                var soLineToInvoices = new Dictionary<int, HashSet<int>>();
                var invToSoLineIds   = new Dictionary<int, HashSet<int>>();
                var invQtyMap        = new Dictionary<int, decimal>();
                foreach (var ml in (await invLinesTask).EnumerateArray())
                {
                    var moveEl = ml.GetProperty("move_id");
                    if (moveEl.ValueKind != JsonValueKind.Array) continue;
                    var moveId = moveEl[0].GetInt32();
                    if (!invMap.ContainsKey(moveId)) continue;

                    var qty = ml.TryGetProperty("quantity", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetDecimal() : 0m;
                    invQtyMap[moveId] = invQtyMap.GetValueOrDefault(moveId) + qty;

                    foreach (var slId in ml.GetProperty("sale_line_ids").EnumerateArray().Select(x => x.GetInt32()))
                    {
                        if (!soLineToInvoices.ContainsKey(slId)) soLineToInvoices[slId] = new();
                        soLineToInvoices[slId].Add(moveId);
                        if (!invToSoLineIds.ContainsKey(moveId)) invToSoLineIds[moveId] = new();
                        invToSoLineIds[moveId].Add(slId);
                    }
                }

                var soProducts        = new Dictionary<int, List<OdooInvoiceLineDto>>();
                var soOrderedMap      = new Dictionary<int, decimal>();
                var soDeliveredMap    = new Dictionary<int, decimal>();
                var soLineDeliveredMap = new Dictionary<int, decimal>();

                foreach (var sl in (await soLinesTask).EnumerateArray())
                {
                    var orderEl = sl.GetProperty("order_id");
                    if (orderEl.ValueKind != JsonValueKind.Array) continue;
                    var soId = orderEl[0].GetInt32();
                    if (!soMap.TryGetValue(soId, out var soEntry)) continue;

                    if (string.IsNullOrEmpty(soEntry.CommitmentDate))
                    {
                        var d = sl.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String
                            ? Date(cd.GetString() ?? "") : "";
                        if (!string.IsNullOrEmpty(d)) soEntry.CommitmentDate = d;
                    }

                    var slId          = sl.GetProperty("id").GetInt32();
                    var prodEl        = sl.GetProperty("product_id");
                    var uomEl         = sl.GetProperty("product_uom");
                    var scsProd       = sl.GetProperty("scs_part_product");
                    var lineQty       = sl.TryGetProperty("product_uom_qty", out var qty) && qty.ValueKind == JsonValueKind.Number ? qty.GetDecimal() : 0m;
                    var linePrice     = sl.TryGetProperty("price_unit",      out var pu)  && pu.ValueKind  == JsonValueKind.Number ? pu.GetDecimal()  : 0m;
                    var lineDeliv     = sl.TryGetProperty("qty_delivered",   out var qd)  && qd.ValueKind  == JsonValueKind.Number ? qd.GetDecimal()  : 0m;
                    var lineInvoiced  = sl.TryGetProperty("qty_invoiced",    out var qi)  && qi.ValueKind  == JsonValueKind.Number ? qi.GetDecimal()  : 0m;
                    var lineCommit    = sl.TryGetProperty("commitment_date", out var lc)  && lc.ValueKind  == JsonValueKind.String ? Date(lc.GetString() ?? "") : "";

                    soLineDeliveredMap[slId] = lineDeliv;
                    soOrderedMap[soId]   = soOrderedMap.GetValueOrDefault(soId)   + lineQty;
                    soDeliveredMap[soId] = soDeliveredMap.GetValueOrDefault(soId) + lineDeliv;

                    var lineInvoices = soLineToInvoices.TryGetValue(slId, out var invIds)
                        ? invIds.Where(invMap.ContainsKey).Select(invId =>
                        {
                            var inv = invMap[invId];
                            var ci  = inv.GetProperty("currency_id");
                            return new OdooLineInvoiceDto
                            {
                                Id             = invId,
                                Name           = Str(inv, "name"),
                                InvoiceDate    = Date(Str(inv, "invoice_date")),
                                InvoiceDateDue = Date(Str(inv, "invoice_date_due")),
                                State          = Str(inv, "state"),
                                PaymentState   = Str(inv, "payment_state"),
                                AmountTotal    = inv.TryGetProperty("amount_total", out var at) && at.ValueKind == JsonValueKind.Number ? at.GetDecimal() : 0m,
                                Currency       = ci.ValueKind == JsonValueKind.Array ? ci[1].GetString() ?? "" : ""
                            };
                        }).ToList()
                        : new List<OdooLineInvoiceDto>();

                    if (!soProducts.ContainsKey(soId)) soProducts[soId] = new();
                    soProducts[soId].Add(new OdooInvoiceLineDto
                    {
                        ProductName    = prodEl.ValueKind  == JsonValueKind.Array ? prodEl[1].GetString()  ?? "" : "",
                        ScsPartName    = scsProd.ValueKind == JsonValueKind.Array ? scsProd[1].GetString() ?? "" : "",
                        Quantity       = lineQty,
                        QtyDelivered   = lineDeliv,
                        QtyInvoiced    = lineInvoiced,
                        CommitmentDate = lineCommit,
                        Uom            = uomEl.ValueKind   == JsonValueKind.Array ? uomEl[1].GetString()   ?? "" : "",
                        UnitPrice      = linePrice,
                        LineAmount     = lineQty * linePrice,
                        Invoices       = lineInvoices
                    });
                }

                var invDeliveredMap = invToSoLineIds.ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value.Sum(slId => soLineDeliveredMap.GetValueOrDefault(slId)));

                var groups = soMap.Values.Select(so =>
                {
                    var (shortName, custRef) = so.PartnerId.HasValue && partnerMap.TryGetValue(so.PartnerId.Value, out var pm)
                        ? pm : ("—", "—");
                    var soLines    = soProducts.GetValueOrDefault(so.Id, new());
                    var totOrd     = soOrderedMap.GetValueOrDefault(so.Id);
                    var totDel     = soDeliveredMap.GetValueOrDefault(so.Id);
                    var calcStatus = totOrd <= 0   ? "full"
                        : totDel <= 0              ? "pending"
                        : totDel >= totOrd          ? "full"
                        : "partial";
                    return new OdooSaleOrderDto
                    {
                        Id                = so.Id,
                        Name              = so.Name,
                        SoDate            = so.SoDate,
                        CustomerShortName = shortName,
                        CustomerRef       = custRef,
                        ShippingAddress   = so.ShippingAddress,
                        NoteForPicking    = so.NoteForPicking,
                        DeliveryStatus    = so.DeliveryStatus,
                        CalcDeliveryStatus = calcStatus,
                        InvoiceStatus     = so.InvoiceStatus,
                        TotalOrdered      = soOrderedMap.GetValueOrDefault(so.Id),
                        TotalDelivered    = soDeliveredMap.GetValueOrDefault(so.Id),
                        CommitmentDate    = so.CommitmentDate,
                        Lines             = soLines,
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
                                    InvoiceDate    = Date(Str(inv, "invoice_date")),
                                    InvoiceDateDue = Date(Str(inv, "invoice_date_due")),
                                    State          = Str(inv, "state"),
                                    PaymentState   = Str(inv, "payment_state"),
                                    TotalQty       = invQtyMap.GetValueOrDefault(invId),
                                    DeliveredQty   = invDeliveredMap.GetValueOrDefault(invId),
                                    AmountUntaxed  = inv.TryGetProperty("amount_untaxed", out var au) && au.ValueKind == JsonValueKind.Number ? au.GetDecimal() : 0m,
                                    AmountTotal    = inv.TryGetProperty("amount_total",   out var at) && at.ValueKind == JsonValueKind.Number ? at.GetDecimal() : 0m,
                                    Currency       = ci.ValueKind == JsonValueKind.Array ? ci[1].GetString() ?? "" : "",
                                    CommitmentDate = Date(Str(inv, "delivery_date")),
                                    Lines          = soLines
                                };
                            }).ToList()
                    };
                }).ToList();

                return Ok(new OdooInvoicesResponseDto
                {
                    SoCount              = soLinesList.Select(l => l.SoName).Distinct().Count(),
                    SoWithInvoices       = groups.Count(g => g.Invoices.Count > 0),
                    TotalInvoices        = invMap.Count,
                    TotalSoLines         = soLinesList.Count,
                    SaleOrders           = groups,
                    SoLines              = soLinesList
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

        private static string Str(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() ?? "" : "";

        private static string Date(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (DateTime.TryParse(s, out var dt))
                return dt.AddHours(7).ToString("yyyy-MM-dd");
            return s.Length >= 10 ? s[..10] : s;
        }

        // Input is a local date string (UTC+7); convert to UTC datetime string for Odoo domain filter.
        private static string UtcStart(string localDate)
            => DateTime.Parse(localDate).AddHours(-7).ToString("yyyy-MM-dd HH:mm:ss");

        private static string UtcEnd(string localDate)
            => DateTime.Parse(localDate).Date.AddDays(1).AddHours(-7).AddSeconds(-1).ToString("yyyy-MM-dd HH:mm:ss");

        private sealed class SaleOrderEntry
        {
            public int       Id              { get; set; }
            public string    Name            { get; set; } = "";
            public string    SoDate          { get; set; } = "";
            public List<int> InvIds          { get; set; } = new();
            public int?      PartnerId       { get; set; }
            public string    ShippingAddress { get; set; } = "";
            public string    NoteForPicking  { get; set; } = "";
            public string    CommitmentDate  { get; set; } = "";
            public string    DeliveryStatus  { get; set; } = "";
            public string    InvoiceStatus   { get; set; } = "";
        }
    }
}
