using System.Globalization;
using System.Text.Json;
using SCS_Portal.Helpers;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public partial class PdPlanService
    {
        // ── One Odoo read_group source per MasBudgetItemRow.actual_source_type ────────────
        //
        // Every source below is the same query shape — one read_group per mapping code, summed
        // into a SaleForecastActualGroup — so they share the one runner (ReadOdooActualAsync)
        // and differ only in the model, the domain and which aggregate lands in Balance vs
        // Quantity. Adding a source type is a record in PdPlanOdooActualSources, not a new
        // reader method plus a dispatch block in the sync loop.
        //
        // OdooMrpRawMaterial is deliberately NOT here: it is a search_read (material_use_qty and
        // scrap_qty are computed, so read_group refuses them) that derives four metrics from one
        // MO population, which a single-query descriptor cannot express. It keeps its own reader
        // in SyncPdPlanActual.cs.

        /// One Odoo query for one mapping code: what to ask for, and how to fold each returned
        /// group into the row's actual.
        private sealed record PdPlanOdooQuery(
            object?[] Domain,
            string[] Fields,
            Action<SaleForecastActualGroup, JsonElement> Accumulate);

        /// <param name="Build">
        /// Returns null when the mapping code cannot be used (unparsable, blank) — the runner then
        /// records no entry for it, exactly as the per-source `continue` guards used to.
        /// </param>
        private sealed record PdPlanOdooSource(
            string SourceType,
            string Model,
            Func<string, DateTime, DateTime, PdPlanOdooQuery?> Build);

        private static string OdooDate(DateTime d) =>
            d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static string OdooDayStart(DateTime d) =>
            Services.Odoo.OdooRpcClient.UtcStart(OdooDate(d));

        private static string OdooDayEnd(DateTime d) =>
            Services.Odoo.OdooRpcClient.UtcEnd(OdooDate(d));

        // ── Accumulators ──────────────────────────────────────────────────────────────────
        // Which aggregate feeds which slot is a property of the source, not of the row: the unit
        // (Pcs/Baht/Kgs) picks between Balance and Quantity later, in the sync loop.

        private static readonly Action<SaleForecastActualGroup, JsonElement> AccumulateBalanceAndQuantity =
            (value, group) =>
            {
                value.Balance += OdooJsonReader.ReadDecimal(group, "balance");
                value.Quantity += OdooJsonReader.ReadDecimal(group, "quantity");
            };

        private static readonly Action<SaleForecastActualGroup, JsonElement> AccumulateBalanceOnly =
            (value, group) => value.Balance += OdooJsonReader.ReadDecimal(group, "balance");

        private static readonly Action<SaleForecastActualGroup, JsonElement> AccumulateValueAndQuantity =
            (value, group) =>
            {
                value.Balance += OdooJsonReader.ReadDecimal(group, "value");
                value.Quantity += OdooJsonReader.ReadDecimal(group, "quantity");
            };

        // Materials rows are stored in Kgs while stock.valuation.layer counts in grams.
        private static readonly Action<SaleForecastActualGroup, JsonElement> AccumulateValueAndQuantityKgs =
            (value, group) =>
            {
                value.Quantity += OdooJsonReader.ReadDecimal(group, "quantity") / 1000m;
                value.Balance += OdooJsonReader.ReadDecimal(group, "value");
            };

        private static Action<SaleForecastActualGroup, JsonElement> AccumulateQuantityFrom(string field) =>
            (value, group) => value.Quantity += OdooJsonReader.ReadDecimal(group, field);

        // ── The sources ───────────────────────────────────────────────────────────────────

        private static readonly PdPlanOdooSource[] PdPlanOdooActualSources =
        {
            // Sale Forecast. The posted/sale-journal/product-line/account_id filters are fixed
            // conventions for this source type; only the line-name prefix is per row.
            new(PdPlanActualSourceType.OdooInvoiceLineNamePrefix, "account.move.line",
                (code, start, end) => new PdPlanOdooQuery(
                    new object?[]
                    {
                        new object[] { "parent_state", "=", "posted" },
                        new object[] { "journal_id.type", "=", "sale" },
                        new object[] { "display_type", "=", "product" },
                        new object[] { "account_id", "in", new[] { 1626, 1627, 1628 } },
                        new object[] { "date", ">=", OdooDate(start) },
                        new object[] { "date", "<=", OdooDate(end) },
                        new object[] { "name", "=like", code }
                    },
                    new[] { "balance:sum", "quantity:sum" },
                    AccumulateBalanceAndQuantity)),

            // PD Plan production, matched on the MO's own name/origin. The mapping code carries
            // both the part token and which stored field to sum; NG runs additionally exclude
            // reason 47.
            new(PdPlanActualSourceType.OdooMrpProduction, "mrp.production",
                (code, start, end) =>
                {
                    if (!TryParseMrpMappingCode(code, out var partToken, out var valueField))
                    {
                        return null;
                    }

                    var domain = new List<object?>
                    {
                        new object[] { "state", "=", "done" },
                        new object[] { "date_finished", ">=", OdooDayStart(start) },
                        new object[] { "date_finished", "<=", OdooDayEnd(end) },
                        "|",
                        new object[] { "name", "ilike", partToken },
                        new object[] { "origin", "ilike", partToken }
                    };

                    if (string.Equals(valueField, "ng_qty", StringComparison.Ordinal))
                    {
                        domain.Add("|");
                        domain.Add(new object[] { "reason_id", "=", false });
                        domain.Add(new object[] { "reason_id", "!=", 47 });
                    }

                    return new PdPlanOdooQuery(
                        domain.ToArray(),
                        new[] { $"{valueField}:sum" },
                        AccumulateQuantityFrom(valueField));
                }),

            // "3.6 Plan Rework": the same name/origin MO population as OdooMrpProduction, narrowed
            // to the runs whose log_note carries a keyword ("งานล้าง"). The NG reason_id filter is
            // deliberately absent — every NG piece on a rework run counts. These MOs are a subset
            // of the plain FI population, so their figures are already inside the "3.5 PD-Plan
            // (FI)" / "NG FI" actuals; the PD Plan derivation subtracts them back out, which is
            // what makes this a deduction rather than a double count.
            new(PdPlanActualSourceType.OdooMrpProductionLogNote, "mrp.production",
                (code, start, end) =>
                {
                    if (!TryParseMrpLogNoteMappingCode(code, out var partToken, out var logNote, out var valueField))
                    {
                        return null;
                    }

                    return new PdPlanOdooQuery(
                        new object?[]
                        {
                            new object[] { "state", "=", "done" },
                            new object[] { "date_finished", ">=", OdooDayStart(start) },
                            new object[] { "date_finished", "<=", OdooDayEnd(end) },
                            new object[] { "log_note", "ilike", logNote },
                            "|",
                            new object[] { "name", "ilike", partToken },
                            new object[] { "origin", "ilike", partToken }
                        },
                        new[] { $"{valueField}:sum" },
                        AccumulateQuantityFrom(valueField));
                }),

            // Purchase FG / Tooling: goods-receipt stock valuation for a configured product
            // category. "reference =ilike GR%" and the create_date range are fixed conventions for
            // this source type (not per-row configurable) — same as Sale Forecast's hardcoded
            // account_id/journal filters. Unlike Sale Forecast's Balance, this value is already a
            // positive purchase cost and must not be negated (see PdPlanActualNonNegatedBahtSources).
            new(PdPlanActualSourceType.OdooStockValuationLayer, "stock.valuation.layer",
                (code, start, end) => string.IsNullOrWhiteSpace(code) ? null : new PdPlanOdooQuery(
                    new object?[]
                    {
                        BuildStockValuationCategoryFilter(code),
                        new object[] { "reference", "=ilike", "GR%" },
                        new object[] { "create_date", ">=", OdooDayStart(start) },
                        new object[] { "create_date", "<=", OdooDayEnd(end) }
                    },
                    new[] { "value:sum", "quantity:sum" },
                    AccumulateValueAndQuantity)),

            // "6.1 Tooling - Less: Used in Month": same category filter as OdooStockValuationLayer
            // (usually the same categ_id list), but the opposite reference filter — "not like GR"
            // (non-goods-receipt stock moves, i.e. usage/consumption) instead of "=ilike GR%".
            // Explicit user-supplied domain, kept verbatim: "not like" with no wildcard, not
            // "=ilike"/"not ilike". Also a positive-cost figure, not negated.
            new(PdPlanActualSourceType.OdooStockValuationUsage, "stock.valuation.layer",
                (code, start, end) => string.IsNullOrWhiteSpace(code) ? null : new PdPlanOdooQuery(
                    new object?[]
                    {
                        BuildStockValuationCategoryFilter(code),
                        new object[] { "reference", "not like", "GR" },
                        new object[] { "create_date", ">=", OdooDayStart(start) },
                        new object[] { "create_date", "<=", OdooDayEnd(end) }
                    },
                    new[] { "value:sum", "quantity:sum" },
                    AccumulateValueAndQuantity)),

            // GL 65600 "Import expenses" — shared by "2. Purchase FG" and "6.1 Stock Tool". The
            // account code is a fixed constant (both items post to the same GL); the name prefix is
            // per row. OdooImportChargeNeg runs the identical query and is negated later by unit —
            // Tool posts as a credit while FG posts as a debit on the same GL.
            new(PdPlanActualSourceType.OdooImportCharge, "account.move.line", BuildImportChargeQuery),
            new(PdPlanActualSourceType.OdooImportChargeNeg, "account.move.line", BuildImportChargeQuery),

            // Weekly GL actual straight from account.move.line for one or more GL account codes.
            // Company-wide with no cost-center filter, matching the monthly ExpenseGlAccountCode
            // path. No partner_id condition, so this type must not be reused for the RequirePartner
            // accounts in MoveLineOnlyAccountConfig (12100/12201). An expense debit balance is
            // already positive — see PdPlanActualNonNegatedBahtSources.
            new(PdPlanActualSourceType.OdooMoveLineAccountCode, "account.move.line",
                (code, start, end) =>
                {
                    var codes = code.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (codes.Length == 0)
                    {
                        return null;
                    }

                    return new PdPlanOdooQuery(
                        new object?[]
                        {
                            new object[] { "parent_state", "=", "posted" },
                            new object[] { "account_id.code", "in", codes },
                            new object[] { "date", ">=", OdooDate(start) },
                            new object[] { "date", "<=", OdooDate(end) }
                        },
                        new[] { "balance:sum" },
                        AccumulateBalanceOnly);
                }),

            // "-Beginning raw material" (Category 4, Materials): unlike every other source here,
            // this is a per-week cumulative snapshot, not a weekly delta — the balance as of the
            // week's own start, using create_date <= the Thailand-day boundary just before the week
            // begins. The end date is ignored on purpose. Matched by category ID, not name (IDs are
            // less likely to be renamed in Odoo). Month Total for this source type is Week 1's
            // value only, not summed — see the isBeginningBalance branch in the sync loop.
            new(PdPlanActualSourceType.OdooStockValuationBeginningBalance, "stock.valuation.layer",
                (code, start, _) => !int.TryParse(code, out var categId) ? null : new PdPlanOdooQuery(
                    new object?[]
                    {
                        new object[] { "categ_id", "=", categId },
                        new object[] { "create_date", "<=", OdooDayEnd(start.Date.AddDays(-1)) }
                    },
                    new[] { "quantity:sum", "value:sum" },
                    AccumulateValueAndQuantityKgs)),

            // "Add: Purchase in Month PD" (Category 4, Materials): a weekly delta like
            // OdooStockValuationLayer, but matched by product code prefix (e.g. "RM%") instead of
            // category. "reference =ilike GR%" is a fixed convention, not per-row.
            new(PdPlanActualSourceType.OdooStockValuationProductCode, "stock.valuation.layer",
                (code, start, end) => string.IsNullOrWhiteSpace(code) ? null : new PdPlanOdooQuery(
                    new object?[]
                    {
                        new object[] { "product_id.default_code", "=ilike", code },
                        new object[] { "reference", "=ilike", "GR%" },
                        new object[] { "create_date", ">=", OdooDayStart(start) },
                        new object[] { "create_date", "<=", OdooDayEnd(end) }
                    },
                    new[] { "quantity:sum", "value:sum" },
                    AccumulateValueAndQuantityKgs))
        };

        // Known keys (ImportChargeFG/ImportChargeTool) keep their legacy English prefix; anything
        // else is used as the literal =ilike prefix, so a row can carry the real Odoo line name —
        // including Thai — in mapping_code. Same convention as OdooInvoiceLineNamePrefix rows,
        // which store "[PT-%" / "[FG-%" verbatim.
        private static PdPlanOdooQuery BuildImportChargeQuery(string code, DateTime start, DateTime end)
        {
            if (!ImportChargeNamePrefixByMappingCode.TryGetValue(code, out var namePrefix))
            {
                namePrefix = code;
            }

            return new PdPlanOdooQuery(
                new object?[]
                {
                    new object[] { "parent_state", "=", "posted" },
                    new object[] { "account_id.code", "in", new[] { "65600" } },
                    new object[] { "date", ">=", OdooDate(start) },
                    new object[] { "date", "<=", OdooDate(end) },
                    new object[] { "name", "=ilike", namePrefix }
                },
                new[] { "balance:sum" },
                AccumulateBalanceOnly);
        }

        /// One read_group per mapping code, summed into that code's actual. Codes the source
        /// cannot build a query for are left out of the result entirely.
        private static async Task<Dictionary<string, SaleForecastActualGroup>> ReadOdooActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            PdPlanOdooSource source,
            IReadOnlyCollection<string> mappingCodes,
            DateTime startDate,
            DateTime endDate)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (var mappingCode in mappingCodes)
            {
                var query = source.Build(mappingCode, startDate, endDate);
                if (query is null)
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    source.Model, query.Domain, query.Fields, Array.Empty<string>());

                var value = new SaleForecastActualGroup();
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in result.EnumerateArray())
                    {
                        query.Accumulate(value, group);
                    }
                }

                actuals[mappingCode] = value;
            }

            return actuals;
        }
    }
}
