using SCS_Portal.Models.Odoo.SaleOrder;
using System.Text.Json;
using SCS_Portal.Services.Odoo.InvoiceReport;

namespace SCS_Portal.Services.Odoo.SaleOrder
{
    public class SaleOrderFetchResult
    {
        public Dictionary<int, SaleOrderEntry> SoAllMap { get; set; } = new();
        public Dictionary<int, SaleOrderEntry> SoMap { get; set; } = new();
        public List<int> AllInvIds { get; set; } = new();
        public List<OdooSoLineDto> SoLines { get; set; } = new();
        public JsonElement RawSoLines { get; set; }
        public Dictionary<int, (string ShortName, string FullName, string Ref)> PartnerMap { get; set; } = new();
        public HashSet<int>? MatchingSoLineIds { get; set; }
    }

    public sealed class SaleOrderEntry
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string SoDate { get; set; } = "";
        public List<int> InvIds { get; set; } = new();
        public int? PartnerId { get; set; }
        public string ShippingAddress { get; set; } = "";
        public string NoteForPicking { get; set; } = "";
        public string CommitmentDate { get; set; } = "";
        public string DeliveryStatus { get; set; } = "";
        public string InvoiceStatus { get; set; } = "";
        public string ClientOrderRef { get; set; } = "";
    }

    public class SaleOrderService : ISaleOrderService
    {
        public async Task<SaleOrderFetchResult> FetchAsync(OdooInvoiceQuery q, OdooRpcClient rpc, List<int>? matchingInvIds = null)
        {
            // ── Build SO domain ───────────────────────────────────────────────
            var soDomain = new List<object?> { new object?[] { "state", "in", new[] { "sale", "done" } } };
            if (!string.IsNullOrWhiteSpace(q.SoName))   soDomain.Add(new object?[] { "name",                              "ilike", q.SoName.Trim() });
            if (!string.IsNullOrWhiteSpace(q.Customer))
            {
                soDomain.Add("|");
                soDomain.Add("|");
                soDomain.Add(new object?[] { "partner_id.Customer_shortname", "ilike", q.Customer.Trim() });
                soDomain.Add(new object?[] { "partner_id.name",               "ilike", q.Customer.Trim() });
                soDomain.Add(new object?[] { "partner_id.ref",                "ilike", q.Customer.Trim() });
            }
            if (!string.IsNullOrWhiteSpace(q.Product))
            {
                soDomain.Add("|");
                soDomain.Add(new object?[] { "order_line.product_id.name",       "ilike", q.Product.Trim() });
                soDomain.Add(new object?[] { "order_line.scs_part_product.name", "ilike", q.Product.Trim() });
            }

            // SO Delivery Date: pre-fetch SO line IDs matching the date range so the SO domain
            // uses  id in [...]  instead of order_line.commitment_date traversal.
            // Traversal evaluates each condition independently across all lines, causing false
            // positives when different lines satisfy the >= and <= separately.
            HashSet<int>? matchingSoLineIds = null;
            if (!string.IsNullOrEmpty(q.SoDeliveryFrom) || !string.IsNullOrEmpty(q.SoDeliveryTo))
            {
                var preLineDomain = new List<object?[]>();
                if (!string.IsNullOrEmpty(q.SoDeliveryFrom)) preLineDomain.Add(new object?[] { "commitment_date", ">=", OdooRpcClient.UtcStart(q.SoDeliveryFrom) });
                if (!string.IsNullOrEmpty(q.SoDeliveryTo))   preLineDomain.Add(new object?[] { "commitment_date", "<=", OdooRpcClient.UtcEnd(q.SoDeliveryTo) });

                var preLinesJson = await rpc.SearchReadAsync("sale.order.line", preLineDomain.ToArray(), new[] { "id", "order_id" });
                var preLines = preLinesJson.EnumerateArray().ToList();
                var matchingSoIds = preLines
                    .Select(sl => { var el = sl.GetProperty("order_id"); return el.ValueKind == JsonValueKind.Array ? el[0].GetInt32() : -1; })
                    .Where(id => id > 0).Distinct().ToList();
                matchingSoLineIds = preLines.Select(sl => sl.GetProperty("id").GetInt32()).ToHashSet();

                if (matchingSoIds.Count == 0)
                    return new SaleOrderFetchResult();

                soDomain.Add(new object?[] { "id", "in", matchingSoIds });
            }

            if (matchingInvIds != null) soDomain.Add(new object?[] { "invoice_ids", "in", matchingInvIds });

            var soJson = await rpc.SearchReadAsync("sale.order", soDomain.ToArray(),
                new[] { "name", "invoice_ids", "date_order", "partner_id",
                        "partner_shipping_id", "note_for_picking", "delivery_status", "invoice_status", "client_order_ref" });

            // ── Parse SOs ─────────────────────────────────────────────────────
            var soAllMap = new Dictionary<int, SaleOrderEntry>();
            var soMap = new Dictionary<int, SaleOrderEntry>();
            var allInvIds = new List<int>();

            foreach (var so in soJson.EnumerateArray())
            {
                var soId = so.GetProperty("id").GetInt32();
                var invIds = so.GetProperty("invoice_ids").EnumerateArray().Select(x => x.GetInt32()).ToList();
                var partnerEl = so.GetProperty("partner_id");
                var shipEl = so.GetProperty("partner_shipping_id");

                var entry = new SaleOrderEntry
                {
                    Id = soId,
                    Name = OdooRpcClient.Str(so, "name"),
                    SoDate = OdooRpcClient.Date(OdooRpcClient.Str(so, "date_order")),
                    InvIds = invIds,
                    PartnerId = partnerEl.ValueKind == JsonValueKind.Array ? partnerEl[0].GetInt32() : null,
                    ShippingAddress = shipEl.ValueKind == JsonValueKind.Array ? shipEl[1].GetString() ?? "" : "",
                    NoteForPicking = OdooRpcClient.Str(so, "note_for_picking"),
                    DeliveryStatus = OdooRpcClient.Str(so, "delivery_status"),
                    InvoiceStatus = OdooRpcClient.Str(so, "invoice_status"),
                    ClientOrderRef = OdooRpcClient.Str(so, "client_order_ref")
                };

                soAllMap[soId] = entry;
                if (invIds.Count > 0) { soMap[soId] = entry; allInvIds.AddRange(invIds); }
            }

            var allSoIds = soAllMap.Keys.ToList();
            var partnerIds = soAllMap.Values.Select(s => s.PartnerId).OfType<int>().Distinct().ToList();

            // ── Fetch SO lines + partners in parallel ─────────────────────────
            var allSoLinesDomain = new List<object?> { new object?[] { "order_id", "in", allSoIds } };
            if (!string.IsNullOrEmpty(q.SoDeliveryFrom)) allSoLinesDomain.Add(new object?[] { "commitment_date", ">=", OdooRpcClient.UtcStart(q.SoDeliveryFrom) });
            if (!string.IsNullOrEmpty(q.SoDeliveryTo))   allSoLinesDomain.Add(new object?[] { "commitment_date", "<=", OdooRpcClient.UtcEnd(q.SoDeliveryTo) });
            if (!string.IsNullOrWhiteSpace(q.Product))
            {
                allSoLinesDomain.Add("|");
                allSoLinesDomain.Add(new object?[] { "product_id.name",       "ilike", q.Product.Trim() });
                allSoLinesDomain.Add(new object?[] { "scs_part_product.name", "ilike", q.Product.Trim() });
            }

            var soLinesTask = rpc.SearchReadAsync("sale.order.line", allSoLinesDomain.ToArray(),
                new[] { "id", "order_id", "name", "commitment_date", "product_id", "product_uom_qty",
                        "product_uom", "price_unit", "price_subtotal", "price_tax", "price_total",
                        "scs_part_product", "qty_delivered", "qty_invoiced" });

            var partnersTask = partnerIds.Count > 0
                ? rpc.SearchReadAsync("res.partner",
                    new object?[] { new object?[] { "id", "in", partnerIds } },
                    new[] { "Customer_shortname", "complete_name", "ref" })
                : Task.FromResult(JsonDocument.Parse("[]").RootElement.Clone());

            await Task.WhenAll(soLinesTask, partnersTask);

            var rawSoLines = await soLinesTask;

            // ── Parse partners ────────────────────────────────────────────────
            var partnerMap = new Dictionary<int, (string ShortName, string FullName, string Ref)>();
            foreach (var p in (await partnersTask).EnumerateArray())
            {
                partnerMap[p.GetProperty("id").GetInt32()] = (
                    p.TryGetProperty("Customer_shortname", out var sn) && sn.ValueKind == JsonValueKind.String ? sn.GetString() ?? "—" : "—",
                    p.TryGetProperty("complete_name", out var cn) && cn.ValueKind == JsonValueKind.String ? cn.GetString() ?? "" : "",
                    p.TryGetProperty("ref", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "—" : "—"
                );
            }

            // ── Build flat SO lines ───────────────────────────────────────────
            var soLinesList = new List<OdooSoLineDto>();
            foreach (var sl in rawSoLines.EnumerateArray())
            {
                var orderEl = sl.GetProperty("order_id");
                if (orderEl.ValueKind != JsonValueKind.Array) continue;
                var soId = orderEl[0].GetInt32();
                if (!soAllMap.TryGetValue(soId, out var soEntry)) continue;

                var prodEl = sl.GetProperty("product_id");
                var uomEl = sl.GetProperty("product_uom");
                var scsProd = sl.GetProperty("scs_part_product");
                var lineQty        = sl.TryGetProperty("product_uom_qty",  out var qty)  && qty.ValueKind  == JsonValueKind.Number ? qty.GetDecimal()  : 0m;
                var linePrice      = sl.TryGetProperty("price_unit",       out var pu)   && pu.ValueKind   == JsonValueKind.Number ? pu.GetDecimal()   : 0m;
                var lineSubtotal   = sl.TryGetProperty("price_subtotal",   out var ps)   && ps.ValueKind   == JsonValueKind.Number ? ps.GetDecimal()   : 0m;
                var lineTax        = sl.TryGetProperty("price_tax",        out var ptax) && ptax.ValueKind == JsonValueKind.Number ? ptax.GetDecimal() : 0m;
                var lineTotal      = sl.TryGetProperty("price_total",      out var pt)   && pt.ValueKind   == JsonValueKind.Number ? pt.GetDecimal()   : 0m;
                var lineName = sl.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String ? nm.GetString() ?? "" : "";
                var trimmedName = lineName.Trim();
                var desc = trimmedName.StartsWith("[")
                    ? (lineName.Contains('\n') ? lineName[(lineName.IndexOf('\n') + 1)..].Trim() : "")
                    : trimmedName;
                var commit = sl.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String ? OdooRpcClient.Date(cd.GetString() ?? "") : "";
                var (shortName, fullName, custRef) = soEntry.PartnerId.HasValue && partnerMap.TryGetValue(soEntry.PartnerId.Value, out var pm) ? pm : ("—", "", "—");

                soLinesList.Add(new OdooSoLineDto
                {
                    SoName = soEntry.Name,
                    SoDate = soEntry.SoDate,
                    CustomerFullName = fullName,
                    CustomerShortName = shortName,
                    CustomerRef = custRef,
                    Po = soEntry.ClientOrderRef,
                    ShippingAddress = soEntry.ShippingAddress,
                    NoteForPicking = soEntry.NoteForPicking,
                    Description = desc,
                    CommitmentDate = commit,
                    ProductName = prodEl.ValueKind == JsonValueKind.Array ? prodEl[1].GetString() ?? "" : "",
                    ScsPartName = scsProd.ValueKind == JsonValueKind.Array ? scsProd[1].GetString() ?? "" : "",
                    Quantity = lineQty,
                    Uom = uomEl.ValueKind == JsonValueKind.Array ? uomEl[1].GetString() ?? "" : "",
                    UnitPrice = linePrice,
                    LineAmount = lineQty * linePrice,
                    PriceSubtotal = lineSubtotal,
                    PriceTax = lineTax,
                    PriceTotal = lineTotal
                });
            }

            return new SaleOrderFetchResult
            {
                SoAllMap = soAllMap,
                SoMap = soMap,
                AllInvIds = allInvIds,
                SoLines = soLinesList,
                RawSoLines = rawSoLines,
                PartnerMap = partnerMap,
                MatchingSoLineIds = matchingSoLineIds
            };
        }
    }
}
