using SCS_Portal.Models.Odoo.Invoice;
using SCS_Portal.Models.Odoo.SaleOrder;
using SCS_Portal.Services.Odoo.Invoice;
using SCS_Portal.Services.Odoo.SaleOrder;
using SCS_Portal.Services.Odoo;
using System.Text.Json;

namespace SCS_Portal.Services.Odoo.InvoiceReport
{
    public class InvoiceReportService : IInvoiceReportService
    {
        private readonly IHttpClientFactory _http;
        private readonly IConfiguration _config;
        private readonly ISaleOrderService _soService;
        private readonly IInvoiceService _invService;
        public InvoiceReportService(IHttpClientFactory http, IConfiguration config, ISaleOrderService soService, IInvoiceService invService)
        {
            _http = http;
            _config = config;
            _soService = soService;
            _invService = invService;
        }
        public async Task<OdooInvoicesResult> GetInvoicesAsync(OdooInvoiceQuery q)
        {
            var baseUrl = _config["Odoo:BaseUrl"]!.TrimEnd('/');
            var db = _config["Odoo:Db"]!;
            var login = _config["Odoo:Username"]!;
            var pass = _config["Odoo:Password"]!;

            var rpc = new OdooRpcClient(_http.CreateClient("Odoo"), baseUrl);
            await rpc.AuthenticateAsync(db, login, pass);

            var matchingInvIds = await _invService.GetMatchingInvIdsAsync(q, rpc);
            if (matchingInvIds != null && matchingInvIds.Count == 0)
                return new OdooInvoicesResult();

            var soResult = await _soService.FetchAsync(q, rpc, matchingInvIds);
            if (soResult.SoAllMap.Count == 0)
                return new OdooInvoicesResult();

            var invResult = await _invService.FetchAsync(q, soResult.AllInvIds, rpc);

            return Assemble(q, soResult, invResult);
        }

        private static OdooInvoicesResult Assemble(
            OdooInvoiceQuery q,
            SaleOrderFetchResult so,
            InvoiceFetchResult inv)
        {
            var soOrderedMap = new Dictionary<int, decimal>();
            var soDeliveredMap = new Dictionary<int, decimal>();
            var soLineDeliveredMap = new Dictionary<int, decimal>();
            var soProducts = new Dictionary<int, List<OdooInvoiceLineDto>>();

            foreach (var sl in so.RawSoLines.EnumerateArray())
            {
                var orderEl = sl.GetProperty("order_id");
                if (orderEl.ValueKind != JsonValueKind.Array) continue;
                var soId = orderEl[0].GetInt32();
                if (!so.SoAllMap.TryGetValue(soId, out var soEntry)) continue;

                // Update earliest commitment date on the SO entry
                if (string.IsNullOrEmpty(soEntry.CommitmentDate))
                {
                    var d = sl.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String
                        ? OdooRpcClient.Date(cd.GetString() ?? "") : "";
                    if (!string.IsNullOrEmpty(d)) soEntry.CommitmentDate = d;
                }

                var slId = sl.GetProperty("id").GetInt32();
                var prodEl = sl.GetProperty("product_id");
                var uomEl = sl.GetProperty("product_uom");
                var scsProd = sl.GetProperty("scs_part_product");
                var lineQty = sl.TryGetProperty("product_uom_qty", out var qty) && qty.ValueKind == JsonValueKind.Number ? qty.GetDecimal() : 0m;
                var linePrice = sl.TryGetProperty("price_unit", out var pu) && pu.ValueKind == JsonValueKind.Number ? pu.GetDecimal() : 0m;
                var lineDeliv = sl.TryGetProperty("qty_delivered", out var qd) && qd.ValueKind == JsonValueKind.Number ? qd.GetDecimal() : 0m;
                var lineInvoiced = sl.TryGetProperty("qty_invoiced", out var qi) && qi.ValueKind == JsonValueKind.Number ? qi.GetDecimal() : 0m;
                var lineCommit = sl.TryGetProperty("commitment_date", out var lc) && lc.ValueKind == JsonValueKind.String ? OdooRpcClient.Date(lc.GetString() ?? "") : "";
                var lineName = sl.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String ? nm.GetString() ?? "" : "";
                var desc = lineName.Contains('\n') ? lineName[(lineName.IndexOf('\n') + 1)..] : "";

                soLineDeliveredMap[slId] = lineDeliv;
                soOrderedMap[soId] = soOrderedMap.GetValueOrDefault(soId) + lineQty;
                soDeliveredMap[soId] = soDeliveredMap.GetValueOrDefault(soId) + lineDeliv;

                var lineInvoices = inv.SoLineToInvoices.TryGetValue(slId, out var invIds)
                    ? invIds.Where(inv.InvMap.ContainsKey).Select(invId =>
                    {
                        var invEl = inv.InvMap[invId];
                        return new OdooLineInvoiceDto
                        {
                            Id = invId,
                            Name = OdooRpcClient.Str(invEl, "name"),
                            InvoiceDate = OdooRpcClient.Date(OdooRpcClient.Str(invEl, "invoice_date")),
                            InvoiceDateDue = OdooRpcClient.Date(OdooRpcClient.Str(invEl, "invoice_date_due")),
                            State = OdooRpcClient.Str(invEl, "state"),
                            PaymentState = OdooRpcClient.Str(invEl, "payment_state"),
                        };
                    }).ToList()
                    : new List<OdooLineInvoiceDto>();

                if (!soProducts.ContainsKey(soId)) soProducts[soId] = new();
                soProducts[soId].Add(new OdooInvoiceLineDto
                {
                    ProductName = prodEl.ValueKind == JsonValueKind.Array ? prodEl[1].GetString() ?? "" : "",
                    ScsPartName = scsProd.ValueKind == JsonValueKind.Array ? scsProd[1].GetString() ?? "" : "",
                    Description = desc,
                    Quantity = lineQty,
                    QtyDelivered = lineDeliv,
                    QtyInvoiced = lineInvoiced,
                    CommitmentDate = lineCommit,
                    Uom = uomEl.ValueKind == JsonValueKind.Array ? uomEl[1].GetString() ?? "" : "",
                    UnitPrice = linePrice,
                    LineAmount = lineQty * linePrice,
                    Invoices = lineInvoices
                });
            }

            var invDeliveredMap = inv.InvToSoLineIds.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Sum(slId => soLineDeliveredMap.GetValueOrDefault(slId)));

            var soLinesList = so.SoLines;

            var saleOrders = so.SoAllMap.Values.Select(soEntry =>
            {
                var (shortName, custRef) = soEntry.PartnerId.HasValue && so.PartnerMap.TryGetValue(soEntry.PartnerId.Value, out var pm)
                    ? pm : ("—", "—");
                var soLines = soProducts.GetValueOrDefault(soEntry.Id, new());
                var totOrd = soOrderedMap.GetValueOrDefault(soEntry.Id);
                var totDel = soDeliveredMap.GetValueOrDefault(soEntry.Id);

                return new OdooSaleOrderDto
                {
                    Id = soEntry.Id,
                    Name = soEntry.Name,
                    SoDate = soEntry.SoDate,
                    CustomerShortName = shortName,
                    CustomerRef = custRef,
                    ShippingAddress = soEntry.ShippingAddress,
                    NoteForPicking = soEntry.NoteForPicking,
                    DeliveryStatus = soEntry.DeliveryStatus,
                    CalcDeliveryStatus = totOrd <= 0 ? "full" : totDel <= 0 ? "pending" : totDel >= totOrd ? "full" : "partial",
                    InvoiceStatus = soEntry.InvoiceStatus,
                    TotalOrdered = totOrd,
                    TotalDelivered = totDel,
                    CommitmentDate = soEntry.CommitmentDate,
                    Lines = soLines,
                    Invoices = soEntry.InvIds.Where(inv.InvMap.ContainsKey).Select(invId =>
                    {
                        var invEl = inv.InvMap[invId];
                        return new OdooInvoiceDto
                        {
                            Id = invId,
                            Name = OdooRpcClient.Str(invEl, "name"),
                            Ref = OdooRpcClient.Str(invEl, "ref"),
                            InvoiceDate = OdooRpcClient.Date(OdooRpcClient.Str(invEl, "invoice_date")),
                            InvoiceDateDue = OdooRpcClient.Date(OdooRpcClient.Str(invEl, "invoice_date_due")),
                            State = OdooRpcClient.Str(invEl, "state"),
                            PaymentState = OdooRpcClient.Str(invEl, "payment_state"),
                            TotalQty = inv.InvQtyMap.GetValueOrDefault(invId),
                            DeliveredQty = invDeliveredMap.GetValueOrDefault(invId),
                            CommitmentDate = OdooRpcClient.Date(OdooRpcClient.Str(invEl, "delivery_date")),
                            Lines = soLines
                        };
                    }).ToList()
                };
            }).ToList();

            return new OdooInvoicesResult
            {
                SoCount = soLinesList.Select(l => l.SoName).Distinct().Count(),
                SoWithInvoices = saleOrders.Count(g => g.Invoices.Count > 0),
                TotalInvoices = inv.InvMap.Count,
                TotalSoLines = soLinesList.Count,
                SaleOrders = saleOrders,
                SoLines = soLinesList
            };
        }
    }
}