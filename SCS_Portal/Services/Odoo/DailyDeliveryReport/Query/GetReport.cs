using System.Text.Json;

namespace SCS_Portal.Services.Odoo.DailyDeliveryReport
{
    // One row per sale.order.line.
    public sealed class DailyDeliveryRow
    {
        // Status icon: "done" = green flag (delivered & invoiced in full), "invoice" = warning
        // (delivered in full, invoice still short), "backorder" = fire (back-order > 0), "" = none.
        public string Status { get; set; } = "";
        public bool StockShortage { get; set; }     // yellow: some stock but short, due today/future
        public bool CriticalShortage { get; set; }   // red: back-order with no stock, or overdue & short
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
        public decimal Left { get; set; }                // Qty - DeliveryQty (what still has to ship)
        public decimal DeliveryQty { get; set; }
        public decimal InvoicedQty { get; set; }
        public decimal Onhand { get; set; }              // scs_part_product qty_available
        public decimal BackOrder { get; set; }           // Qty - DeliveryQty where line delivery date < today
        // Per-warehouse on-hand of the SCS part (stock.quant quantity, internal locations), shown last.
        public decimal Fm { get; set; }   // FORMING (FM01)
        public decimal Tp { get; set; }   // TAPPING (TP01)
        public decimal Ct { get; set; }   // CUTTING (CT01)
        public decimal Fi { get; set; }   // FINAL_INSPECTION (FI01)
        public decimal Os { get; set; }   // OUTSOURCE (OS01)
        // FG01 on-hand, packaging rule (the part's own stock). Post-processed into a running
        // balance per SCS part — see the FG allocation pass at the end of GetReportAsync.
        public decimal Fg { get; set; }
        public decimal Diff { get; set; }      // running Fg - Left: what this row leaves for the next one
        public decimal TotalFg { get; set; }   // raw FG01 on-hand, never deducted (same for every row of a part)
    }

    public sealed class DailyDeliveryReportResult
    {
        public string ReportDate { get; set; } = "";
        public List<DailyDeliveryRow> Rows { get; set; } = new();
    }

    public partial class DailyDeliveryReportService
    {
        public async Task<DailyDeliveryReportResult> GetReportAsync(
            string? maxDate = null, string? status = null, string? customer = null,
            string? custPart = null, string? scsPart = null, string? scsCode = null,
            int? scanMonths = null, string? diff = null)
        {
            // Delay / Back Order are always measured against the REAL current day.
            var todayDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

            // Upper-bound delivery date the user picked (required on the UI; default to today).
            if (string.IsNullOrWhiteSpace(maxDate))
                maxDate = DateTime.UtcNow.AddHours(7).ToString("yyyy-MM-dd");
            var maxDateOnly = DateOnly.Parse(maxDate);

            // How far back the back-order scan looks. Open back-orders don't realistically stretch
            // back years, so this caps the scan so it can't grow without bound. Configurable.
            // The UI picks the window (12/6/3); fall back to config, then 6. Clamp to a sane range.
            var months = scanMonths
                ?? (int.TryParse(_config["Odoo:DailyDelivery:BackorderScanMonths"], out var m) ? m : 6);
            if (months < 1) months = 6;
            var floorDate = maxDateOnly.AddMonths(-months).ToString("yyyy-MM-dd");

            var rpc = CreateRpc();
            await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);

            // 1. Fetch only the lines we'll actually display, to keep the Odoo payload small:
            //    (a) lines due ON the max date — kept regardless, so pull full fields directly;
            //    (b) older (within the scan window) / undated lines — a cheap scan (id + the two qty
            //        fields) finds the real back-orders (qty - delivered > 0), then we pull full
            //        fields for just those ids.
            //    Can't test qty_delivered < qty in a domain (no field-to-field compare), hence the
            //    two-step scan instead of one heavy query.
            var fullFields = new[] { "order_id", "name", "commitment_date", "product_id", "scs_part_product",
                                     "product_uom_qty", "qty_delivered", "qty_invoiced" };
            var scanFields = new[] { "id", "product_uom_qty", "qty_delivered" };
            var states = new[] { "sale", "done" };

            // Line-level filters pushed into the Odoo domain (customer is filtered in C# below —
            // it spans several partner fields). Appended to both line queries as extra AND terms.
            var lineFilters = new List<object?>();
            if (status == "started") lineFilters.Add(new object?[] { "qty_delivered", ">", 0 });
            else if (status == "notstarted") lineFilters.Add(new object?[] { "qty_delivered", "=", 0 });
            if (!string.IsNullOrWhiteSpace(custPart)) lineFilters.Add(new object?[] { "product_id", "ilike", custPart.Trim() });
            if (!string.IsNullOrWhiteSpace(scsPart)) lineFilters.Add(new object?[] { "scs_part_product", "ilike", scsPart.Trim() });
            if (!string.IsNullOrWhiteSpace(scsCode)) lineFilters.Add(new object?[] { "scs_part_product.default_code", "ilike", scsCode.Trim() });

            var onMaxDomain = new List<object?>
            {
                new object?[] { "order_id.state", "in", states },
                new object?[] { "commitment_date", ">=", OdooRpcClient.UtcStart(maxDate) },
                new object?[] { "commitment_date", "<=", OdooRpcClient.UtcEnd(maxDate) }
            };
            onMaxDomain.AddRange(lineFilters);
            var onMaxTask = rpc.SearchReadAsync("sale.order.line", onMaxDomain.ToArray(), fullFields);

            var scanDomain = new List<object?>
            {
                new object?[] { "order_id.state", "in", states },
                "|",
                // overdue but within the scan window (floor .. just before max date)
                "&",
                new object?[] { "commitment_date", ">=", OdooRpcClient.UtcStart(floorDate) },
                new object?[] { "commitment_date", "<", OdooRpcClient.UtcStart(maxDate) },
                // undated lines are always included (no date to floor against)
                new object?[] { "commitment_date", "=", false }
            };
            scanDomain.AddRange(lineFilters);
            var scanTask = rpc.SearchReadAsync("sale.order.line", scanDomain.ToArray(), scanFields);

            await Task.WhenAll(onMaxTask, scanTask);

            var lines = (await onMaxTask).EnumerateArray().ToList();

            // Real back-orders only: keep the ids whose remaining qty is still positive.
            var backorderIds = (await scanTask).EnumerateArray()
                .Where(l => Dec(l, "product_uom_qty") - Dec(l, "qty_delivered") > 0m)
                .Select(l => l.GetProperty("id").GetInt32())
                .ToList();

            if (backorderIds.Count > 0)
            {
                var boJson = await rpc.SearchReadAsync("sale.order.line",
                    new object?[] { new object?[] { "id", "in", backorderIds } },
                    fullFields);
                lines.AddRange(boJson.EnumerateArray());
            }

            var soIds = lines
                .Select(sl => { var el = sl.GetProperty("order_id"); return el.ValueKind == JsonValueKind.Array ? el[0].GetInt32() : -1; })
                .Where(id => id > 0).Distinct().ToList();

            if (soIds.Count == 0)
                return new DailyDeliveryReportResult { ReportDate = maxDate };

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
                return new DailyDeliveryReportResult { ReportDate = maxDate };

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

            // 4b. On-hand for the FM/TP/CT/FI/OS/FG columns, grouped by location. We fetch every
            //     internal-location stock of products sharing a part's SCS code (default_code) — the
            //     bare base, in-process WIP, and other packaging variants — keeping each product's
            //     name + the column its location maps to, so the row build can pick which products
            //     count (Wh() rule). Each column takes its whole warehouse via the location
            //     "<WHCODE>/..." prefix (FG = all of FG01). stock.quant groups by variant, so map
            //     each variant back to its default_code.
            var scsCodes = scsMap.Values.Select(v => v.Code).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
            var stockByCode = new Dictionary<string, List<(string Name, string Col, decimal Qty)>>();
            if (scsCodes.Count > 0)
            {
                var quantJson = await rpc.ReadGroupAsync("stock.quant",
                    new object?[]
                    {
                        new object?[] { "product_id.default_code", "in", scsCodes },
                        new object?[] { "location_id.usage", "=", "internal" }
                    },
                    new[] { "quantity:sum" },
                    new[] { "product_id", "location_id" });
                var groups = quantJson.EnumerateArray().ToList();

                // variant id → default_code (the products sharing a code are the part's stages)
                var variantIds = groups
                    .Select(g => g.GetProperty("product_id"))
                    .Where(e => e.ValueKind == JsonValueKind.Array)
                    .Select(e => e[0].GetInt32()).Distinct().ToList();

                var variantToCode = new Dictionary<int, string>();
                if (variantIds.Count > 0)
                {
                    var vJson = await rpc.SearchReadAsync("product.product",
                        new object?[] { new object?[] { "id", "in", variantIds } },
                        new[] { "default_code" });
                    foreach (var v in vJson.EnumerateArray())
                        variantToCode[v.GetProperty("id").GetInt32()] = Str(v, "default_code");
                }

                foreach (var g in groups)
                {
                    var prodEl = g.GetProperty("product_id");
                    var locEl = g.GetProperty("location_id");
                    if (prodEl.ValueKind != JsonValueKind.Array || locEl.ValueKind != JsonValueKind.Array) continue;
                    if (!variantToCode.TryGetValue(prodEl[0].GetInt32(), out var code) || string.IsNullOrEmpty(code)) continue;
                    var col = ColumnForLocation(locEl[1].GetString() ?? "");
                    if (string.IsNullOrEmpty(col)) continue;
                    var pname = OdooRpcClient.StripOdooRef(prodEl[1].GetString() ?? "");
                    if (!stockByCode.TryGetValue(code, out var list)) { list = new(); stockByCode[code] = list; }
                    list.Add((pname, col, Dec(g, "quantity")));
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
                var partCode = "";
                var onhand = 0m;
                if (scsId.HasValue && scsMap.TryGetValue(scsId.Value, out var sm))
                {
                    partCode = sm.Code;
                    onhand = sm.Onhand;
                }
                var scsPartName = scsEl.ValueKind == JsonValueKind.Array
                    ? OdooRpcClient.StripOdooRef(scsEl[1].GetString() ?? "") : "";

                // Warehouse column = sum of same-code products that are THIS part (exact) or are not
                // a packaging variant (the bare base + in-process/outsource stages). Other packaging
                // variants share the code but are excluded.
                decimal Wh(string col)
                {
                    if (string.IsNullOrEmpty(partCode) || !stockByCode.TryGetValue(partCode, out var list)) return 0m;
                    return list.Where(e => e.Col == col && (e.Name == scsPartName || !IsPackaging(e.Name)))
                               .Sum(e => e.Qty);
                }

                // Same as Wh but without the packaging filter — sums every same-code product.
                decimal WhAll(string col)
                {
                    if (string.IsNullOrEmpty(partCode) || !stockByCode.TryGetValue(partCode, out var list)) return 0m;
                    return list.Where(e => e.Col == col).Sum(e => e.Qty);
                }

                var lineDate = l.TryGetProperty("commitment_date", out var cd) && cd.ValueKind == JsonValueKind.String
                    ? OdooRpcClient.Date(cd.GetString() ?? "") : "";
                var hasDate = DateOnly.TryParse(lineDate, out var ld);

                // Keep: lines ON the max date (all), plus still-short lines that are either
                // before the max date or undated. Fully-delivered older/undated lines are dropped.
                var isOnMax = hasDate && ld == maxDateOnly;
                var isBeforeMax = hasDate && ld < maxDateOnly;
                if (!isOnMax && !(remaining > 0m && (isBeforeMax || !hasDate))) continue;

                // Delay / Back Order are relative to REAL today: still short AND (overdue OR no date).
                var isPast = hasDate && ld < todayDate;
                var isBackorder = remaining > 0m && (isPast || !hasDate);

                // Status: fully delivered + invoiced → done; fully delivered, invoice short →
                // invoice (warning); on back-order → backorder (fire); otherwise no icon.
                var statusVal = delivered == qty
                    ? (invoiced == qty ? "done" : "invoice")
                    : (isBackorder ? "backorder" : "");

                // Description: line name is "[REF] code\ndescription"; take the part after the newline
                var name = Str(l, "name");
                var trimmed = name.Trim();
                var desc = trimmed.StartsWith("[")
                    ? (name.Contains('\n') ? name[(name.IndexOf('\n') + 1)..].Trim() : "")
                    : trimmed;

                var (code, custName, shortName) = so.PartnerId.HasValue && partnerMap.TryGetValue(so.PartnerId.Value, out var pm)
                    ? pm : ("", "", "");

                // Warehouse on-hand columns (computed once so we can also sum them for the highlight).
                var fmVal = Wh("FM");
                var tpVal = Wh("TP");
                var ctVal = Wh("CT");
                var fiVal = IsPackaging(scsPartName) ? WhAll("FI") : Wh("FI");
                var osVal = Wh("OS");
                var fgVal = Wh("FG");
                var whSum = fmVal + tpVal + ctVal + fiVal + osVal + fgVal;

                // Row highlight. Red (critical): a back-order with no warehouse stock at all, OR an
                // overdue line whose on-hand can't cover what's left. Yellow: some stock but short,
                // for a line due today or later. Red takes priority over yellow.
                var criticalShortage = (remaining > 0m && whSum == 0m)
                    || (isPast && onhand < remaining);
                var stockShortage = !criticalShortage
                    && onhand > 0m && onhand < remaining && hasDate && ld >= todayDate;

                rows.Add(new DailyDeliveryRow
                {
                    Status = statusVal,
                    StockShortage = stockShortage,
                    CriticalShortage = criticalShortage,
                    SoName = so.Name,
                    DeliveryDate = lineDate,
                    CustomerCode = code,
                    CustomerName = custName,
                    ShortName = shortName,
                    ShipTo = so.ShipTo,
                    CustomerPartName = prodEl.ValueKind == JsonValueKind.Array ? OdooRpcClient.StripOdooRef(prodEl[1].GetString() ?? "") : "",
                    CustomerPo = so.Po,
                    ScsCode = partCode,
                    ScsPart = scsPartName,
                    Description = desc,
                    Qty = qty,
                    Left = remaining,
                    DeliveryQty = delivered,
                    InvoicedQty = invoiced,
                    Onhand = onhand,
                    BackOrder = isBackorder ? remaining : 0m,
                    // FI sums all same-code stock for a packaging part (e.g. "...-C1BNL2000"),
                    // but uses the packaging rule for a base part. FG always uses the packaging rule.
                    Fm = fmVal,
                    Tp = tpVal,
                    Ct = ctVal,
                    Fi = fiVal,
                    Os = osVal,
                    Fg = fgVal,
                    TotalFg = fgVal
                });
            }

            // Customer filter (C#): matches across name / short name / code.
            IEnumerable<DailyDeliveryRow> result = rows;
            if (!string.IsNullOrWhiteSpace(customer))
            {
                var c = customer.Trim().ToLowerInvariant();
                result = result.Where(r =>
                    $"{r.CustomerName} {r.ShortName} {r.CustomerCode}".ToLowerInvariant().Contains(c));
            }

            var ordered = result.OrderBy(r => r.DeliveryDate).ThenBy(r => r.SoName).ToList();

            // FG as a running stock balance per SCS part: the first row of a part shows its real
            // FG01 on-hand, and every later row of that same part shows what the rows above it left
            // over (previous FG - previous Left), through to the part's last row. Walked in display
            // order, so stock is consumed oldest-delivery-first (FIFO). Goes negative on purpose —
            // a negative FG is how much that part is short. Diff is that same subtraction shown on
            // the row itself (= the next row's FG); TotalFg keeps the undeducted FG01 on-hand.
            var fgBalance = new Dictionary<string, decimal>();
            foreach (var r in ordered)
            {
                if (string.IsNullOrEmpty(r.ScsPart)) continue;   // no part = nothing to allocate
                var key = $"{r.ScsCode}|{r.ScsPart}";
                if (fgBalance.TryGetValue(key, out var carried)) r.Fg = carried;
                r.Diff = r.Fg - r.Left;
                fgBalance[key] = r.Diff;
            }

            // Diff filter comes last on purpose: Diff doesn't exist until the pass above has run,
            // and that pass has to walk every row of a part or the running balance would be wrong.
            // Diff == 0 (stock exactly covers the row) counts as positive, so every row falls in
            // one bucket or the other — including part-less rows, whose Diff stays 0.
            if (diff == "positive") ordered = ordered.Where(r => r.Diff >= 0m).ToList();
            else if (diff == "negative") ordered = ordered.Where(r => r.Diff < 0m).ToList();

            return new DailyDeliveryReportResult
            {
                ReportDate = maxDate,
                Rows = ordered
            };
        }
    }
}
