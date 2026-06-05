using SCS_Portal.Models.Odoo.Invoice;
using SCS_Portal.Models.Odoo.SaleOrder;
using SCS_Portal.Services.Odoo.Invoice;
using SCS_Portal.Services.Odoo.SaleOrder;
using SCS_Portal.Services.Odoo.Product;
using SCS_Portal.Services.Odoo.Customer;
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
        private readonly IProductService _productService;
        private readonly IProductTemplateService _productTemplateService;
        private readonly ICustomerService _customerService;
        public InvoiceReportService(IHttpClientFactory http, IConfiguration config, ISaleOrderService soService, IInvoiceService invService, IProductService productService, IProductTemplateService productTemplateService, ICustomerService customerService)
        {
            _http = http;
            _config = config;
            _soService = soService;
            _invService = invService;
            _productService = productService;
            _productTemplateService = productTemplateService;
            _customerService = customerService;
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

            var invResult = await _invService.FetchAsync(q, soResult.AllInvIds, rpc, soResult.MatchingSoLineIds);

            var partnerIds = soResult.SoAllMap.Values.Select(s => s.PartnerId).OfType<int>().Distinct().ToList();
            var productCodesTask       = _productService.FetchDefaultCodesAsync(invResult.ProductIds, rpc);
            var analyticAccountsTask   = _productTemplateService.FetchAnalyticAccountsAsync(invResult.ScsProductIds, rpc);
            var customerGroupsTask     = _customerService.FetchCustomerGroupsAsync(partnerIds, rpc);
            await Task.WhenAll(productCodesTask, analyticAccountsTask, customerGroupsTask);

            return Assemble(q, soResult, invResult, await productCodesTask, await analyticAccountsTask, await customerGroupsTask);
        }

        private static OdooInvoicesResult Assemble(
            OdooInvoiceQuery q,
            SaleOrderFetchResult so,
            InvoiceFetchResult inv,
            Dictionary<int, string> productCodes,
            Dictionary<int, (string Boi, string Barcode, string PartType)> analyticAccounts,
            Dictionary<int, string> customerGroups)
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
                var trimmedName = lineName.Trim();
                var desc = trimmedName.StartsWith("[")
                    ? (lineName.Contains('\n') ? lineName[(lineName.IndexOf('\n') + 1)..].Trim() : "")
                    : trimmedName;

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
                    SlId = slId,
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
                var (shortName, fullName, custRef) = soEntry.PartnerId.HasValue && so.PartnerMap.TryGetValue(soEntry.PartnerId.Value, out var pm)
                    ? pm : ("—", "", "—");
                var soLines = soProducts.GetValueOrDefault(soEntry.Id, new());
                var totOrd = soOrderedMap.GetValueOrDefault(soEntry.Id);
                var totDel = soDeliveredMap.GetValueOrDefault(soEntry.Id);

                var customerGroup = soEntry.PartnerId.HasValue
                    ? customerGroups.GetValueOrDefault(soEntry.PartnerId.Value, "")
                    : "";

                return new OdooSaleOrderDto
                {
                    Id = soEntry.Id,
                    Name = soEntry.Name,
                    SoDate = soEntry.SoDate,
                    CustomerFullName = fullName,
                    CustomerShortName = shortName,
                    CustomerGroup = customerGroup,
                    CustomerRef = custRef,
                    Po = soEntry.ClientOrderRef,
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
                        var slIds = inv.InvToSoLineIds.GetValueOrDefault(invId);
                        var lineQtyMap = inv.InvLineQtyMap.GetValueOrDefault(invId);
                        var rawAcctLines = inv.InvAccountingLines.TryGetValue(invId, out var ral) ? ral : new List<AccountingLineData>();
                        var soLineAmtMap = rawAcctLines
                            .SelectMany(al => al.SoLineIds.Select(slId => (slId, al)))
                            .GroupBy(x => x.slId)
                            .ToDictionary(
                                g => g.Key,
                                g => (
                                    Gross: g.Sum(x => x.al.PriceSubtotal),
                                    Tax:   g.Sum(x => x.al.PriceTotal - x.al.PriceSubtotal),
                                    Net:   g.Sum(x => x.al.PriceTotal)
                                ));

                        var invLines = slIds == null ? new List<OdooInvoiceLineDto>()
                            : soLines
                                .Where(l => slIds.Contains(l.SlId))
                                .Select(l =>
                                {
                                    soLineAmtMap.TryGetValue(l.SlId, out var amt);
                                    return new OdooInvoiceLineDto
                                    {
                                        SlId = l.SlId,
                                        ProductName = l.ProductName,
                                        ScsPartName = l.ScsPartName,
                                        Description = l.Description,
                                        Quantity = l.Quantity,
                                        QtyDelivered = l.QtyDelivered,
                                        QtyInvoiced = l.QtyInvoiced,
                                        InvoicedQty = lineQtyMap?.GetValueOrDefault(l.SlId) ?? 0m,
                                        CommitmentDate = l.CommitmentDate,
                                        Uom = l.Uom,
                                        UnitPrice = l.UnitPrice,
                                        LineAmount = l.LineAmount,
                                        PriceSubtotal = amt.Gross,
                                        PriceTax = amt.Tax,
                                        PriceTotal = amt.Net,
                                        Invoices = l.Invoices
                                    };
                                }).ToList();
                        var accountingLines = rawAcctLines.Select(al => new OdooAccountingLineDto
                            {
                                MoveLineId    = al.MoveLineId,
                                Description   = al.LineName.Contains('\n') ? al.LineName[(al.LineName.IndexOf('\n') + 1)..] : "",
                                Barcode       = analyticAccounts.TryGetValue(al.ScsProductId, out var scs) ? scs.Barcode ?? "" : "",
                                PartType      = scs.PartType ?? "",
                                ItemCode      = productCodes.GetValueOrDefault(al.ProductId, ""),
                                ProductName   = OdooRpcClient.StripOdooRef(al.ProductRawName),
                                ScsPartName   = OdooRpcClient.StripOdooRef(al.ScsRawName),
                                Boi           = scs.Boi ?? "",
                                Quantity      = al.Quantity,
                                PriceUnit     = al.PriceUnit,
                                PriceSubtotal = al.PriceSubtotal,
                                PriceTax      = al.PriceTotal - al.PriceSubtotal,
                                PriceTotal    = al.PriceTotal,
                                AccountName   = al.AccountName
                            }).ToList();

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
                            AmountUntaxed = rawAcctLines.Sum(al => al.PriceSubtotal),
                            AmountTotal = rawAcctLines.Sum(al => al.PriceTotal),
                            CommitmentDate = OdooRpcClient.Date(OdooRpcClient.Str(invEl, "delivery_date")),
                            Lines = invLines,
                            AccountingLines = accountingLines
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