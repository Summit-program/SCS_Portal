using System.Text.Json;

namespace SCS_Portal.Services.Odoo.DailyDeliveryReport
{
    // One row per sale.order.line.
    public sealed class DailyDeliveryRow
    {
        public bool HasDelivery { get; set; }    // Status: green flag (delivered > 0) vs fire (= 0)
        public bool StockShortage { get; set; }  // yellow background: Onhand < (Qty - DeliveryQty)
        public string SoName { get; set; } = "";
        public string DeliveryDate { get; set; } = "";   // SO line commitment_date
        public string CustomerCode { get; set; } = "";   // partner ref
        public string CustomerName { get; set; } = "";   // partner complete_name
        public string ShortName { get; set; } = "";      // partner Customer_shortname
        public string ShipTo { get; set; } = "";         // partner_shipping_id
        public string CustomerPartName { get; set; } = ""; // SO line product_id
        public string CustomerPo { get; set; } = "";     // SO client_order_ref
        public string ScsCode { get; set; } = "";        // scs_part_product default_code
        public string ScsPart { get; set; } = "";        // scs_part_product display name
        public string Description { get; set; } = "";
        public decimal Qty { get; set; }
        public decimal DeliveryQty { get; set; }
        public decimal InvoicedQty { get; set; }
        public decimal Onhand { get; set; }              // scs_part_product qty_available
        public decimal Delay { get; set; }               // Qty where line delivery date < today
        public decimal BackOrder { get; set; }           // Qty - DeliveryQty where line delivery date < today
    }

    public sealed class DailyDeliveryReportResult
    {
        public string ReportDate { get; set; } = "";
        public List<DailyDeliveryRow> Rows { get; set; } = new();
    }

    public partial class DailyDeliveryReportService
    {
        public async Task<DailyDeliveryReportResult> GetReportAsync()
        {
            var today = DateTime.UtcNow.AddHours(7).ToString("yyyy-MM-dd"); // Bangkok day
            var todayDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

            var rpc = CreateRpc();
            await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);

            // 1. Two parallel queries (both restricted to confirmed orders via order_id.state):
            //    (a) lines due today — show all (delivered or not);
            //    (b) back-order candidates — lines that are overdue OR have no delivery date.
            //        Matches InvoiceViewer's rule: not-fully-delivered AND (date < today OR no date).
            //        Can't test qty_delivered < qty in a domain (no field-to-field compare), so the
            //        build loop trims the fully-delivered ones (`remaining <= 0`).
            var lineFields = new[] { "order_id", "name", "commitment_date", "product_id", "scs_part_product",
                                     "product_uom_qty", "qty_delivered", "qty_invoiced" };
            var states = new[] { "sale", "done" };

            var todayLinesTask = rpc.SearchReadAsync("sale.order.line",
                new object?[]
                {
                    new object?[] { "order_id.state", "in", states },
                    new object?[] { "commitment_date", ">=", OdooRpcClient.UtcStart(today) },
                    new object?[] { "commitment_date", "<=", OdooRpcClient.UtcEnd(today) }
                },
                lineFields);

            var backorderLinesTask = rpc.SearchReadAsync("sale.order.line",
                new object?[]
                {
                    new object?[] { "order_id.state", "in", states },
                    "|",
                    new object?[] { "commitment_date", "<", OdooRpcClient.UtcStart(today) },
                    new object?[] { "commitment_date", "=", false }
                },
                lineFields);

            await Task.WhenAll(todayLinesTask, backorderLinesTask);

            var lines = (await todayLinesTask).EnumerateArray()
                .Concat((await backorderLinesTask).EnumerateArray())
                .ToList();

            var soIds = lines
                .Select(sl => { var el = sl.GetProperty("order_id"); return el.ValueKind == JsonValueKind.Array ? el[0].GetInt32() : -1; })
                .Where(id => id > 0).Distinct().ToList();

            if (soIds.Count == 0)
                return new DailyDeliveryReportResult { ReportDate = today };

            // 2. Headers of those SOs (state-filtered). Lines whose SO isn't sale/done are dropped
            //    in the build loop below (soMap lookup).
            var soJson = await rpc.SearchReadAsync("sale.order",
                new object?[]
                {
                    new object?[] { "state", "in", new[] { "sale", "done" } },
                    new object?[] { "id", "in", soIds }
                },
                new[] { "name", "partner_id", "partner_shipping_id", "client_order_ref" });

            var soMap = new Dictionary<int, SoHeader>();
            var partnerIds = new HashSet<int>();
            foreach (var so in soJson.EnumerateArray())
            {
                var id = so.GetProperty("id").GetInt32();
                var partnerEl = so.GetProperty("partner_id");
                var shipEl = so.GetProperty("partner_shipping_id");
                int? pid = partnerEl.ValueKind == JsonValueKind.Array ? partnerEl[0].GetInt32() : null;
                if (pid.HasValue) partnerIds.Add(pid.Value);

                soMap[id] = new SoHeader
                {
                    Name = Str(so, "name"),
                    PartnerId = pid,
                    ShipTo = shipEl.ValueKind == JsonValueKind.Array ? shipEl[1].GetString() ?? "" : "",
                    Po = Str(so, "client_order_ref")
                };
            }

            if (soMap.Count == 0)
                return new DailyDeliveryReportResult { ReportDate = today };

            // 3. Partners → code / name / short name
            var partnerMap = new Dictionary<int, (string Code, string Name, string Short)>();
            if (partnerIds.Count > 0)
            {
                var pJson = await rpc.SearchReadAsync("res.partner",
                    new object?[] { new object?[] { "id", "in", partnerIds.ToList() } },
                    new[] { "ref", "complete_name", "Customer_shortname" });
                foreach (var p in pJson.EnumerateArray())
                {
                    partnerMap[p.GetProperty("id").GetInt32()] = (
                        Str(p, "ref"),
                        Str(p, "complete_name"),
                        Str(p, "Customer_shortname"));
                }
            }

            // 4. SCS products (product.template) → default_code + on-hand qty
            var scsIds = lines
                .Select(l => l.GetProperty("scs_part_product"))
                .Where(e => e.ValueKind == JsonValueKind.Array)
                .Select(e => e[0].GetInt32())
                .Distinct().ToList();

            var scsMap = new Dictionary<int, (string Code, decimal Onhand)>();
            if (scsIds.Count > 0)
            {
                var prodJson = await rpc.SearchReadAsync("product.template",
                    new object?[] { new object?[] { "id", "in", scsIds } },
                    new[] { "default_code", "qty_available" });
                foreach (var pr in prodJson.EnumerateArray())
                {
                    scsMap[pr.GetProperty("id").GetInt32()] = (Str(pr, "default_code"), Dec(pr, "qty_available"));
                }
            }

            // 5. Build rows
            var rows = new List<DailyDeliveryRow>();
            foreach (var l in lines)
            {
                var orderEl = l.GetProperty("order_id");
                if (orderEl.ValueKind != JsonValueKind.Array) continue;
                if (!soMap.TryGetValue(orderEl[0].GetInt32(), out var so)) continue;

                var prodEl = l.GetProperty("product_id");
                var scsEl = l.GetProperty("scs_part_product");
                int? scsId = scsEl.ValueKind == JsonValueKind.Array ? scsEl[0].GetInt32() : null;

                var qty = Dec(l, "product_uom_qty");
                var delivered = Dec(l, "qty_delivered");
                var invoiced = Dec(l, "qty_invoiced");
                var remaining = qty - delivered;
                var onhand = scsId.HasValue && scsMap.TryGetValue(scsId.Value, out var sm) ? sm.Onhand : 0m;

                var lineDate = l.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String
                    ? OdooRpcClient.Date(cd.GetString() ?? "") : "";
                var hasDate = DateOnly.TryParse(lineDate, out var ld);
                var isToday = hasDate && ld == todayDate;
                var isPast = hasDate && ld < todayDate;
                // Back order, same rule as InvoiceViewer: still short AND (overdue OR no date).
                var isBackorder = remaining > 0m && (isPast || !hasDate);

                // Keep today's lines (all) plus back-order lines; drop everything else
                // (e.g. overdue/undated lines that are already fully delivered).
                if (!isToday && !isBackorder) continue;

                // Description: line name is "[REF] code\ndescription"; take the part after the newline
                var name = Str(l, "name");
                var trimmed = name.Trim();
                var desc = trimmed.StartsWith("[")
                    ? (name.Contains('\n') ? name[(name.IndexOf('\n') + 1)..].Trim() : "")
                    : trimmed;

                var (code, custName, shortName) = so.PartnerId.HasValue && partnerMap.TryGetValue(so.PartnerId.Value, out var pm)
                    ? pm : ("", "", "");

                rows.Add(new DailyDeliveryRow
                {
                    HasDelivery = delivered > 0,
                    StockShortage = onhand < remaining,
                    SoName = so.Name,
                    DeliveryDate = lineDate,
                    CustomerCode = code,
                    CustomerName = custName,
                    ShortName = shortName,
                    ShipTo = so.ShipTo,
                    CustomerPartName = prodEl.ValueKind == JsonValueKind.Array ? OdooRpcClient.StripOdooRef(prodEl[1].GetString() ?? "") : "",
                    CustomerPo = so.Po,
                    ScsCode = scsId.HasValue && scsMap.TryGetValue(scsId.Value, out var sm2) ? sm2.Code : "",
                    ScsPart = scsEl.ValueKind == JsonValueKind.Array ? OdooRpcClient.StripOdooRef(scsEl[1].GetString() ?? "") : "",
                    Description = desc,
                    Qty = qty,
                    DeliveryQty = delivered,
                    InvoicedQty = invoiced,
                    Onhand = onhand,
                    Delay = isPast ? qty : 0m,
                    BackOrder = isBackorder ? remaining : 0m
                });
            }

            return new DailyDeliveryReportResult
            {
                ReportDate = today,
                Rows = rows.OrderByDescending(r => r.DeliveryDate).ThenBy(r => r.SoName).ToList()
            };
        }
    }
}
