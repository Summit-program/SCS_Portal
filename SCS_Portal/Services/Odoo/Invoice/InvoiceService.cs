using System.Text.Json;
using SCS_Portal.Services.Odoo.InvoiceReport;

namespace SCS_Portal.Services.Odoo.Invoice
{
    public class InvoiceFetchResult
    {
        public Dictionary<int, JsonElement> InvMap { get; set; } = new();
        public Dictionary<int, decimal> InvQtyMap { get; set; } = new();
        public Dictionary<int, HashSet<int>> SoLineToInvoices { get; set; } = new();
        public Dictionary<int, HashSet<int>> InvToSoLineIds { get; set; } = new();
    }

    public class InvoiceService : IInvoiceService
    {
        public async Task<InvoiceFetchResult> FetchAsync(OdooInvoiceQuery q, List<int> allInvIds, OdooRpcClient rpc)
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
                new[] { "move_id", "sale_line_ids", "quantity" });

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

            foreach (var ml in (await invLinesTask).EnumerateArray())
            {
                var moveEl = ml.GetProperty("move_id");
                if (moveEl.ValueKind != JsonValueKind.Array) continue;
                var moveId = moveEl[0].GetInt32();
                if (!invMap.ContainsKey(moveId)) continue;

                var qty = ml.TryGetProperty("quantity", out var ql) && ql.ValueKind == JsonValueKind.Number ? ql.GetDecimal() : 0m;
                invQtyMap[moveId] = invQtyMap.GetValueOrDefault(moveId) + qty;

                foreach (var slId in ml.GetProperty("sale_line_ids").EnumerateArray().Select(x => x.GetInt32()))
                {
                    if (!soLineToInvoices.ContainsKey(slId)) soLineToInvoices[slId] = new();
                    soLineToInvoices[slId].Add(moveId);
                    if (!invToSoLineIds.ContainsKey(moveId)) invToSoLineIds[moveId] = new();
                    invToSoLineIds[moveId].Add(slId);
                }
            }

            // Only keep invoices that are actually linked to at least one SO line
            var referencedInvIds = soLineToInvoices.Values
                .SelectMany(ids => ids)
                .ToHashSet();

            return new InvoiceFetchResult
            {
                InvMap = invMap
                    .Where(kvp => referencedInvIds.Contains(kvp.Key))
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
                InvQtyMap = invQtyMap,
                SoLineToInvoices = soLineToInvoices,
                InvToSoLineIds = invToSoLineIds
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
