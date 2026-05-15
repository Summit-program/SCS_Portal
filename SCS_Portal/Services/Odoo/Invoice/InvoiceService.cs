using System.Text.Json;
using SCS_Portal.Services.Odoo.InvoiceReport;

namespace SCS_Portal.Services.Odoo.Invoice
{
    public class AccountingLineData
    {
        public int MoveLineId { get; set; }
        public List<int> SoLineIds { get; set; } = new();
        public int ProductId { get; set; }
        public int ScsProductId { get; set; }
        public string LineName { get; set; } = "";
        public string ProductRawName { get; set; } = "";
        public string ScsRawName { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal PriceUnit { get; set; }
        public decimal PriceSubtotal { get; set; }
        public decimal PriceTotal { get; set; }
        public string AccountName { get; set; } = "";
    }

    public class InvoiceFetchResult
    {
        public Dictionary<int, JsonElement> InvMap { get; set; } = new();
        public Dictionary<int, decimal> InvQtyMap { get; set; } = new();
        public Dictionary<int, HashSet<int>> SoLineToInvoices { get; set; } = new();
        public Dictionary<int, HashSet<int>> InvToSoLineIds { get; set; } = new();
        public Dictionary<int, Dictionary<int, decimal>> InvLineQtyMap { get; set; } = new();
        public Dictionary<int, List<AccountingLineData>> InvAccountingLines { get; set; } = new();
        public List<int> ProductIds { get; set; } = new();
        public List<int> ScsProductIds { get; set; } = new();
    }

    public class InvoiceService : IInvoiceService
    {
        public async Task<InvoiceFetchResult> FetchAsync(OdooInvoiceQuery q, List<int> allInvIds, OdooRpcClient rpc, HashSet<int>? matchingSoLineIds = null)
        {
            if (allInvIds.Count == 0) return new InvoiceFetchResult();

            var uniqueInvIds = allInvIds.Distinct().ToList();

            var invoicesDomain = new List<object?[]>
            {
                new object?[] { "id", "in", uniqueInvIds },
                new object?[] { "state", "!=", "cancel" }
            };
            if (!string.IsNullOrEmpty(q.Invoice))         invoicesDomain.Add(new object?[] { "name",          "ilike", q.Invoice.Trim() });
            if (!string.IsNullOrEmpty(q.InvDeliveryFrom)) invoicesDomain.Add(new object?[] { "invoice_date",  ">=",    q.InvDeliveryFrom });
            if (!string.IsNullOrEmpty(q.InvDeliveryTo))   invoicesDomain.Add(new object?[] { "invoice_date",  "<=",    q.InvDeliveryTo });
            if (!string.IsNullOrEmpty(q.InvShippingFrom)) invoicesDomain.Add(new object?[] { "delivery_date", ">=",    q.InvShippingFrom });
            if (!string.IsNullOrEmpty(q.InvShippingTo))   invoicesDomain.Add(new object?[] { "delivery_date", "<=",    q.InvShippingTo });

            var invLinesDomain = new object?[]
            {
                new object?[] { "move_id", "in", uniqueInvIds },
                new object?[] { "sale_line_ids", "!=", false }
            };

            var rawInvoicesTask = rpc.SearchReadAsync("account.move", invoicesDomain.ToArray(),
                new[] { "name", "ref", "invoice_date", "invoice_date_due", "state", "payment_state", "delivery_date" });
            var invLinesTask = rpc.SearchReadAsync("account.move.line", invLinesDomain,
                new[] { "move_id", "sale_line_ids", "quantity", "price_unit", "price_subtotal", "price_total", "account_id", "product_id", "scs_part_product", "name" });

            await Task.WhenAll(rawInvoicesTask, invLinesTask);

            // ── Build invMap ──────────────────────────────────────────────────
            var invMap = new Dictionary<int, JsonElement>();
            var rawInvoices = await rawInvoicesTask;
            foreach (var inv in rawInvoices.EnumerateArray())
            {
                var id = inv.GetProperty("id").GetInt32();
                invMap[id] = inv;
            }

            // ── Build invoice line maps ────────────────────────────────────────
            var invQtyMap = new Dictionary<int, decimal>();
            var soLineToInvoices = new Dictionary<int, HashSet<int>>();
            var invToSoLineIds = new Dictionary<int, HashSet<int>>();
            var invLineQtyMap = new Dictionary<int, Dictionary<int, decimal>>();
            var invAccountingLines = new Dictionary<int, List<AccountingLineData>>();
            var productIdSet = new HashSet<int>();
            var scsProductIdSet = new HashSet<int>();

            foreach (var ml in (await invLinesTask).EnumerateArray())
            {
                var moveEl = ml.GetProperty("move_id");
                if (moveEl.ValueKind != JsonValueKind.Array) continue;
                var moveId = moveEl[0].GetInt32();
                if (!invMap.ContainsKey(moveId)) continue;

                var qty = ml.TryGetProperty("quantity", out var ql) && ql.ValueKind == JsonValueKind.Number ? ql.GetDecimal() : 0m;
                invQtyMap[moveId] = invQtyMap.GetValueOrDefault(moveId) + qty;

                var saleLineIds = ml.GetProperty("sale_line_ids").EnumerateArray().Select(x => x.GetInt32()).ToList();
                foreach (var slId in saleLineIds)
                {
                    if (!soLineToInvoices.ContainsKey(slId)) soLineToInvoices[slId] = new();
                    soLineToInvoices[slId].Add(moveId);
                    if (!invToSoLineIds.ContainsKey(moveId)) invToSoLineIds[moveId] = new();
                    invToSoLineIds[moveId].Add(slId);
                    if (!invLineQtyMap.ContainsKey(moveId)) invLineQtyMap[moveId] = new();
                    invLineQtyMap[moveId][slId] = invLineQtyMap[moveId].GetValueOrDefault(slId) + qty;
                }

                var priceUnit     = ml.TryGetProperty("price_unit",     out var pu) && pu.ValueKind == JsonValueKind.Number ? pu.GetDecimal() : 0m;
                var priceSubtotal = ml.TryGetProperty("price_subtotal", out var ps) && ps.ValueKind == JsonValueKind.Number ? ps.GetDecimal() : 0m;
                var priceTotal    = ml.TryGetProperty("price_total",    out var pt) && pt.ValueKind == JsonValueKind.Number ? pt.GetDecimal() : 0m;
                var acctEl        = ml.TryGetProperty("account_id",     out var aid) && aid.ValueKind == JsonValueKind.Array ? aid : default;
                var acctName      = acctEl.ValueKind == JsonValueKind.Array ? (acctEl[1].GetString() ?? "") : "";
                var prodEl        = ml.TryGetProperty("product_id",     out var pid) && pid.ValueKind == JsonValueKind.Array ? pid : default;
                var prodId        = prodEl.ValueKind == JsonValueKind.Array ? prodEl[0].GetInt32() : 0;
                var prodRawName   = prodEl.ValueKind == JsonValueKind.Array ? (prodEl[1].GetString() ?? "") : "";
                var scsEl         = ml.TryGetProperty("scs_part_product", out var scs) && scs.ValueKind == JsonValueKind.Array ? scs : default;
                var scsRawName    = scsEl.ValueKind == JsonValueKind.Array ? (scsEl[1].GetString() ?? "") : "";
                var scsId         = scsEl.ValueKind == JsonValueKind.Array ? scsEl[0].GetInt32() : 0;

                if (prodId > 0) productIdSet.Add(prodId);
                if (scsId > 0) scsProductIdSet.Add(scsId);
                if (!invAccountingLines.ContainsKey(moveId)) invAccountingLines[moveId] = new();
                invAccountingLines[moveId].Add(new AccountingLineData
                {
                    MoveLineId      = ml.GetProperty("id").GetInt32(),
                    SoLineIds       = saleLineIds,
                    ProductId       = prodId,
                    ScsProductId    = scsId,
                    LineName        = ml.TryGetProperty("name", out var mlName) && mlName.ValueKind == JsonValueKind.String ? mlName.GetString() ?? "" : "",
                    ProductRawName  = prodRawName,
                    ScsRawName      = scsRawName,
                    Quantity        = qty,
                    PriceUnit       = priceUnit,
                    PriceSubtotal   = priceSubtotal,
                    PriceTotal      = priceTotal,
                    AccountName     = acctName
                });
            }

            // Only keep invoices that are actually linked to at least one SO line
            var referencedInvIds = soLineToInvoices.Values
                .SelectMany(ids => ids)
                .ToHashSet();

            // If a delivery-date filter was active, further restrict to invoices whose
            // SO lines are within the matching set (prevents extra invoices from same SO
            // but different lines with different commitment dates).
            if (matchingSoLineIds?.Count > 0)
            {
                var deliveryFilteredIds = invToSoLineIds
                    .Where(kvp => kvp.Value.Any(slId => matchingSoLineIds.Contains(slId)))
                    .Select(kvp => kvp.Key)
                    .ToHashSet();
                referencedInvIds.IntersectWith(deliveryFilteredIds);
            }

            return new InvoiceFetchResult
            {
                InvMap = invMap
                    .Where(kvp => referencedInvIds.Contains(kvp.Key))
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
                InvQtyMap = invQtyMap,
                SoLineToInvoices = soLineToInvoices,
                InvToSoLineIds = invToSoLineIds,
                InvLineQtyMap = invLineQtyMap,
                InvAccountingLines = invAccountingLines,
                ProductIds = productIdSet.ToList(),
                ScsProductIds = scsProductIdSet.ToList()
            };
        }

        // Pre-filter: get invoice IDs matching invoice-level filters before SO query
        public async Task<List<int>?> GetMatchingInvIdsAsync(OdooInvoiceQuery q, OdooRpcClient rpc)
        {
            var hasInvFilter =
                !string.IsNullOrEmpty(q.Invoice) ||
                !string.IsNullOrEmpty(q.InvDeliveryFrom) || !string.IsNullOrEmpty(q.InvDeliveryTo) ||
                !string.IsNullOrEmpty(q.InvShippingFrom) || !string.IsNullOrEmpty(q.InvShippingTo);

            if (!hasInvFilter) return null;

            var domain = new List<object?[]> { new object?[] { "state", "!=", "cancel" } };
            if (!string.IsNullOrEmpty(q.Invoice)) domain.Add(new object?[] { "name", "ilike", q.Invoice.Trim() });
            if (!string.IsNullOrEmpty(q.InvDeliveryFrom)) domain.Add(new object?[] { "invoice_date", ">=", q.InvDeliveryFrom });
            if (!string.IsNullOrEmpty(q.InvDeliveryTo)) domain.Add(new object?[] { "invoice_date", "<=", q.InvDeliveryTo });
            if (!string.IsNullOrEmpty(q.InvShippingFrom)) domain.Add(new object?[] { "delivery_date", ">=", q.InvShippingFrom });
            if (!string.IsNullOrEmpty(q.InvShippingTo)) domain.Add(new object?[] { "delivery_date", "<=", q.InvShippingTo });

            var json = await rpc.SearchReadAsync("account.move", domain.ToArray(), new[] { "id" });
            return json.EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToList();
        }
    }
}
