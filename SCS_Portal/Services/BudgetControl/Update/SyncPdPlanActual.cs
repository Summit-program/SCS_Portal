using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Helpers;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class PdPlanActualSyncResponse
    {
        public bool Success { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int WeekCount { get; set; }
        public int UpdatedRowCount { get; set; }
        public int UnresolvedRowCount { get; set; }
        public List<string> UnresolvedMappings { get; set; } = new();
        public string SyncedAt { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public partial class BudgetControlService
    {
        private sealed class PdPlanActualTarget
        {
            public int ItemId { get; init; }
            public int RowR { get; init; }
            public string ActualSourceType { get; init; } = string.Empty;
            public string OdooMappingCode { get; init; } = string.Empty;
            public string Unit { get; init; } = string.Empty;

            public string ActualKey => $"{ActualSourceType}:{OdooMappingCode}";
        }

        private sealed class SaleForecastActualGroup
        {
            public decimal Balance { get; set; }
            public decimal Quantity { get; set; }
        }

        /// <summary>
        /// Pulls configured Odoo actual sources once per configured week, stores them in
        /// TrnBudgetWeek, and rolls the four week values into TrnBudgetMonth. The source
        /// is selected by MasBudgetItemRow.actual_source_type and MasBudgetItemRowMapping.
        /// </summary>
        public async Task<PdPlanActualSyncResponse> SyncPdPlanActualAsync(
            int year, int month, string employeeId)
        {
            var response = new PdPlanActualSyncResponse { Year = year, Month = month };
            if (year <= 0 || month is < 1 or > 12)
            {
                response.Message = "Invalid year or month.";
                return response;
            }

            if (await IsBudgetMonthFrozenAsync(year, month))
            {
                response.Message = "This month is frozen. Unfreeze it before syncing Actual.";
                return response;
            }

            var weekConfigs = await GetBudgetWeekConfigsAsync(year, month);
            if (weekConfigs.Count != 4 || weekConfigs.Any(c => !c.StartDate.HasValue || !c.EndDate.HasValue))
            {
                response.Message = "Configure all four week date ranges before syncing Actual.";
                return response;
            }

            var dbRows = await _s1context.MasBudgetItemRow
                .AsNoTracking()
                .Where(r => r.budget_item_row_isactive &&
                            !r.budget_item_iscalculated &&
                            (r.actual_source_type == PdPlanActualSourceType.OdooInvoiceLineNamePrefix ||
                             r.actual_source_type == PdPlanActualSourceType.OdooMrpProduction ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationLayer ||
                             r.actual_source_type == PdPlanActualSourceType.OdooImportChargeFg ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationBeginningBalance ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationProductCode) &&
                            (r.budget_item_unit == "Pcs" || r.budget_item_unit == "Baht" || r.budget_item_unit == "Kgs"))
                .ToListAsync();

            // Sale Forecast/MRP Production mappings are always single-value (never a pipe list),
            // so .First() per row is the documented invariant, not a lossy shortcut — see
            // 2026-07-31_SaleForecastMrp_MasBudgetItemRowMapping_Migrate.sql. A row with more than
            // one child-table code here would indicate a data problem upstream, not a normal case.
            var rowIds = dbRows.Select(r => r.budget_item_row_id).ToList();
            var mappingCodeByRowId = (await _s1context.MasBudgetItemRowMapping
                    .AsNoTracking()
                    .Where(m => rowIds.Contains(m.budget_item_row_id))
                    .ToListAsync())
                .GroupBy(m => m.budget_item_row_id)
                .ToDictionary(g => g.Key, g => g.First().mapping_code);

            var targets = dbRows
                .Where(r => mappingCodeByRowId.ContainsKey(r.budget_item_row_id))
                .Select(r => new PdPlanActualTarget
                {
                    ItemId = r.budget_item_id,
                    RowR = r.budget_item_row_r
                        ?? (r.budget_item_id * 100 + r.budget_item_row_order - 1),
                    ActualSourceType = r.actual_source_type!.Trim(),
                    OdooMappingCode = mappingCodeByRowId[r.budget_item_row_id].Trim(),
                    Unit = r.budget_item_unit.Trim()
                })
                .ToList();

            if (targets.Count == 0)
            {
                response.Message = "No mapped Odoo Pcs/Baht rows were found to sync.";
                return response;
            }

            var odoo = BuildOdooClient();
            await odoo.AuthenticateAsync(
                _config["Odoo:Db"] ?? throw new InvalidOperationException("Odoo:Db not configured"),
                _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"),
                _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured"));

            var namePrefixes = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooInvoiceLineNamePrefix, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var mrpMappings = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooMrpProduction, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var stockValuationCategoryNames = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooStockValuationLayer, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var importChargeFgCodes = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooImportChargeFg, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var beginningBalanceCategoryIds = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooStockValuationBeginningBalance, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var productCodePrefixes = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooStockValuationProductCode, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var actualByWeek = new Dictionary<int, Dictionary<string, SaleForecastActualGroup>>();
            foreach (var config in weekConfigs.OrderBy(c => c.WeekNo))
            {
                var weekActuals = new Dictionary<string, SaleForecastActualGroup>(
                    StringComparer.OrdinalIgnoreCase);

                if (namePrefixes.Length > 0)
                {
                    var saleActuals = await ReadSaleForecastActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, namePrefixes);
                    foreach (var actual in saleActuals)
                    {
                        weekActuals[$"OdooInvoiceLineNamePrefix:{actual.Key}"] = actual.Value;
                    }
                }

                if (mrpMappings.Length > 0)
                {
                    var mrpActuals = await ReadMrpProductionActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, mrpMappings);
                    foreach (var actual in mrpActuals)
                    {
                        weekActuals[$"OdooMrpProduction:{actual.Key}"] = actual.Value;
                    }
                }

                if (stockValuationCategoryNames.Length > 0)
                {
                    var stockValuationActuals = await ReadStockValuationActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, stockValuationCategoryNames);
                    foreach (var actual in stockValuationActuals)
                    {
                        weekActuals[$"OdooStockValuationLayer:{actual.Key}"] = actual.Value;
                    }
                }

                if (importChargeFgCodes.Length > 0)
                {
                    var importChargeFgActuals = await ReadImportChargeFgActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, importChargeFgCodes);
                    foreach (var actual in importChargeFgActuals)
                    {
                        weekActuals[$"OdooImportChargeFg:{actual.Key}"] = actual.Value;
                    }
                }

                if (beginningBalanceCategoryIds.Length > 0)
                {
                    var beginningBalanceActuals = await ReadStockValuationBeginningBalanceActualAsync(
                        odoo, config.StartDate!.Value, beginningBalanceCategoryIds);
                    foreach (var actual in beginningBalanceActuals)
                    {
                        weekActuals[$"OdooStockValuationBeginningBalance:{actual.Key}"] = actual.Value;
                    }
                }

                if (productCodePrefixes.Length > 0)
                {
                    var productCodeActuals = await ReadStockValuationProductCodeActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, productCodePrefixes);
                    foreach (var actual in productCodeActuals)
                    {
                        weekActuals[$"OdooStockValuationProductCode:{actual.Key}"] = actual.Value;
                    }
                }

                actualByWeek[config.WeekNo] = weekActuals;
            }

            var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
            var now = DateTimeHelper.NowUnspecified;

            await using var transaction = await _s1context.Database.BeginTransactionAsync();

            var itemIds = targets.Select(t => t.ItemId).Distinct().ToList();
            var months = await _s1context.TrnBudgetMonth
                .Where(m => itemIds.Contains(m.budget_item_id) &&
                            m.budget_year == year &&
                            m.budget_month_no == month &&
                            m.budget_month_isactive)
                .ToListAsync();

            foreach (var target in targets)
            {
                if (months.Any(m => m.budget_item_id == target.ItemId && m.budget_item_row_r == target.RowR))
                    continue;

                _s1context.TrnBudgetMonth.Add(new TrnBudgetMonthModel
                {
                    budget_year = year,
                    budget_month_no = month,
                    budget_item_id = target.ItemId,
                    budget_item_row_r = target.RowR,
                    budget_month_isactive = true,
                    budget_month_isfrozen = false,
                    created_by = modifierName,
                    created_date = now
                });
            }

            await _s1context.SaveChangesAsync();

            var monthByKey = (await _s1context.TrnBudgetMonth
                    .Where(m => itemIds.Contains(m.budget_item_id) &&
                                m.budget_year == year &&
                                m.budget_month_no == month &&
                                m.budget_month_isactive)
                    .ToListAsync())
                .GroupBy(m => (m.budget_item_id, m.budget_item_row_r))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(m => m.budget_month_id).First());

            var monthRows = monthByKey.Values.ToList();
            var monthIds = monthRows.Select(m => m.budget_month_id).ToList();
            var weeks = await _s1context.TrnBudgetWeek
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            foreach (var target in targets)
            {
                var monthRow = monthByKey[(target.ItemId, target.RowR)];
                for (var weekNo = 1; weekNo <= 4; weekNo++)
                {
                    if (weeks.Any(w => w.budget_month_id == monthRow.budget_month_id && w.budget_week_no == weekNo))
                        continue;

                    _s1context.TrnBudgetWeek.Add(new TrnBudgetWeekModel
                    {
                        budget_month_id = monthRow.budget_month_id,
                        budget_week_no = weekNo,
                        budget_week_start_date = weekConfigs[weekNo - 1].StartDate,
                        budget_week_end_date = weekConfigs[weekNo - 1].EndDate,
                        budget_week_isactive = true,
                        budget_week_isfrozen = false,
                        created_by = modifierName,
                        created_date = now
                    });
                }
            }

            await _s1context.SaveChangesAsync();

            weeks = await _s1context.TrnBudgetWeek
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            if (weeks.Any(w => w.budget_week_isfrozen &&
                               monthRows.Any(m => m.budget_month_id == w.budget_month_id)))
            {
                response.Message = "One or more PD Plan weeks are frozen. Unfreeze them before syncing Actual.";
                await transaction.RollbackAsync();
                return response;
            }

            var unresolvedKeys = new List<string>();

            foreach (var target in targets)
            {
                var monthRow = monthByKey[(target.ItemId, target.RowR)];
                var monthWeeks = weeks.Where(w => w.budget_month_id == monthRow.budget_month_id).ToList();
                var targetUnresolved = false;

                foreach (var week in monthWeeks)
                {
                    var group = actualByWeek[week.budget_week_no]
                        .GetValueOrDefault(target.ActualKey);
                    if (group == null)
                    {
                        targetUnresolved = true;
                        continue;
                    }

                    // Baht sign differs by source: Sale Forecast's Balance is an accounting
                    // credit that needs flipping to read positive; sources in
                    // PdPlanActualNonNegatedBahtSources are already a positive cost figure and
                    // must not be negated. Every non-Baht unit (Pcs, Kgs, ...) uses Quantity —
                    // checked as "not Baht" rather than an allowlist of exactly "Pcs", so Kgs
                    // (Beginning raw material) is handled the same way without another branch.
                    var isNonNegatedBaht = PdPlanActualNonNegatedBahtSources.Contains(
                        target.ActualSourceType, StringComparer.OrdinalIgnoreCase);
                    week.budget_week_actual = string.Equals(target.Unit, "Baht", StringComparison.OrdinalIgnoreCase)
                        ? (isNonNegatedBaht ? group.Balance : -group.Balance)
                        : group.Quantity;
                    week.modified_by = modifierName;
                    week.modified_date = now;
                }

                if (targetUnresolved)
                    unresolvedKeys.Add($"{target.ActualSourceType}:{target.OdooMappingCode}");

                // Beginning Balance's weeks are independent point-in-time snapshots, not weekly
                // deltas — summing all 4 would give a meaningless ~4x figure. Month Total for
                // this source type is Week 1's value alone (the balance as of the true start of
                // the month); every other source type keeps the existing sum-of-4-weeks total.
                var isBeginningBalance = string.Equals(target.ActualSourceType,
                    PdPlanActualSourceType.OdooStockValuationBeginningBalance, StringComparison.OrdinalIgnoreCase);
                monthRow.budget_month_actual = isBeginningBalance
                    ? (monthWeeks.FirstOrDefault(w => w.budget_week_no == 1) is { } week1
                        ? week1.budget_week_actual_override ?? week1.budget_week_actual ?? 0
                        : 0)
                    : monthWeeks.Sum(w => w.budget_week_actual_override ?? w.budget_week_actual ?? 0);
                monthRow.modified_by = modifierName;
                monthRow.modified_date = now;
            }

            await _s1context.SaveChangesAsync();
            await transaction.CommitAsync();

            var distinctUnresolved = unresolvedKeys
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                .ToList();

            response.Success = true;
            response.WeekCount = 4;
            response.UpdatedRowCount = targets.Count;
            response.UnresolvedRowCount = distinctUnresolved.Count;
            response.UnresolvedMappings = distinctUnresolved;
            response.SyncedAt = now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
            response.Message = distinctUnresolved.Count > 0
                ? $"PD Plan Odoo Actual synced for 4 weeks ({targets.Count} rows updated, {distinctUnresolved.Count} unresolved mapping(s): {string.Join(", ", distinctUnresolved)})."
                : $"PD Plan Odoo Actual synced for 4 weeks ({targets.Count} rows updated).";
            return response;
        }

        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadSaleForecastActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> namePrefixes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var namePrefix in namePrefixes)
            {
                var result = await odoo.ReadGroupAsync(
                    "account.move.line",
                    new object?[]
                    {
                        new object[] { "parent_state", "=", "posted" },
                        new object[] { "journal_id.type", "=", "sale" },
                        new object[] { "display_type", "=", "product" },
                        new object[] { "account_id", "in", new[] { 1626, 1627, 1628 } },
                        new object[] { "date", ">=", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                        new object[] { "date", "<=", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                        new object[] { "name", "=like", namePrefix }
                    },
                    new[] { "balance:sum", "quantity:sum" },
                    Array.Empty<string>());

                var value = new SaleForecastActualGroup();
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in result.EnumerateArray())
                    {
                        value.Balance += ReadDecimal(group, "balance");
                        value.Quantity += ReadDecimal(group, "quantity");
                    }
                }

                actuals[namePrefix] = value;
            }

            return actuals;
        }

        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadMrpProductionActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> mappingCodes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var mappingCode in mappingCodes)
            {
                if (!TryParseMrpMappingCode(mappingCode, out var partToken, out var valueField))
                {
                    continue;
                }

                var domain = new List<object?>
                {
                    new object[] { "state", "=", "done" },
                    new object[] { "date_finished", ">=", ToOdooProductionStart(startDate) },
                    new object[] { "date_finished", "<=", ToOdooProductionEnd(endDate) },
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

                var result = await odoo.ReadGroupAsync(
                    "mrp.production",
                    domain.ToArray(),
                    new[] { $"{valueField}:sum" },
                    Array.Empty<string>());

                var value = new SaleForecastActualGroup();
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in result.EnumerateArray())
                    {
                        value.Quantity += ReadDecimal(group, valueField);
                    }
                }

                actuals[mappingCode] = value;
            }

            return actuals;
        }

        // Purchase FG: goods-receipt stock valuation for a configured product category.
        // "reference =ilike GR%" and the create_date plain-date range are fixed conventions for
        // this source type (not per-row configurable) — same pattern as Sale Forecast's hardcoded
        // account_id/journal filters. Unlike Sale Forecast's Balance, this value is already a
        // positive purchase cost and must not be negated (see the isStockValuation branch in the
        // main sync loop).
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadStockValuationActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> categoryNames)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var categoryName in categoryNames)
            {
                if (string.IsNullOrWhiteSpace(categoryName))
                {
                    continue;
                }

                // categ_id.name (related-field dot notation), not a numeric ID — Accounting
                // configures this by category name in the mapping editor, same as GL Group.
                // "=ilike" with no wildcard is an exact, case-insensitive match, so a capitalization
                // typo doesn't silently fail to resolve.
                var result = await odoo.ReadGroupAsync(
                    "stock.valuation.layer",
                    new object?[]
                    {
                        new object[] { "categ_id.name", "=ilike", categoryName },
                        new object[] { "reference", "=ilike", "GR%" },
                        new object[] { "create_date", ">=", Services.Odoo.OdooRpcClient.UtcStart(startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) },
                        new object[] { "create_date", "<=", Services.Odoo.OdooRpcClient.UtcEnd(endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) }
                    },
                    new[] { "value:sum", "quantity:sum" },
                    Array.Empty<string>());

                var value = new SaleForecastActualGroup();
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in result.EnumerateArray())
                    {
                        value.Balance += ReadDecimal(group, "value");
                        value.Quantity += ReadDecimal(group, "quantity");
                    }
                }

                actuals[categoryName] = value;
            }

            return actuals;
        }

        // "Import expenses" under "2. Purchase FG": account code and name prefix are fixed C#
        // constants, not per-row configurable (explicit user decision — only this one item needs
        // it today). The query itself doesn't depend on the mapping code at all, so it runs once
        // per week and the same result is applied to every distinct code seen (in practice, just
        // one). Baht-only; no quantity/Pcs component.
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadImportChargeFgActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> mappingCodes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);

            var result = await odoo.ReadGroupAsync(
                "account.move.line",
                new object?[]
                {
                    new object[] { "parent_state", "=", "posted" },
                    new object[] { "account_id.code", "in", new[] { "65600" } },
                    new object[] { "date", ">=", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                    new object[] { "date", "<=", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                    new object[] { "name", "=ilike", "Import Charge FG%" }
                },
                new[] { "balance:sum" },
                Array.Empty<string>());

            var value = new SaleForecastActualGroup();
            if (result.ValueKind == JsonValueKind.Array)
            {
                foreach (var group in result.EnumerateArray())
                {
                    value.Balance += ReadDecimal(group, "balance");
                }
            }

            foreach (var mappingCode in mappingCodes)
            {
                actuals[mappingCode] = value;
            }

            return actuals;
        }

        // "-Beginning raw material" (Category 4, Materials): unlike every other source above,
        // this is a per-week cumulative snapshot, not a weekly delta — each week's value is the
        // stock.valuation.layer balance as of that week's own start, using create_date <= the
        // Thailand-day boundary just before the week begins (reusing the same TH->UTC boundary
        // convention as MRP Production, since a point-in-time cutoff needs it far more than a
        // week-long range does). Matched by category ID, not name — explicit user decision
        // (IDs are less likely to be renamed in Odoo than display names). Quantity is divided by
        // 1000 to convert into Kgs; Baht uses value as-is (see PdPlanActualNonNegatedBahtSources).
        // Month Total for this source type is Week 1's value only, not summed — see the
        // isBeginningBalance branch in the main sync loop.
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadStockValuationBeginningBalanceActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime weekStartDate,
            IReadOnlyCollection<string> categoryIds)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);
            var cutoff = ToOdooProductionEnd(weekStartDate.Date.AddDays(-1));

            foreach (var categoryId in categoryIds)
            {
                if (!int.TryParse(categoryId, out var categId))
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    "stock.valuation.layer",
                    new object?[]
                    {
                        new object[] { "categ_id", "=", categId },
                        new object[] { "create_date", "<=", cutoff }
                    },
                    new[] { "quantity:sum", "value:sum" },
                    Array.Empty<string>());

                var value = new SaleForecastActualGroup();
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in result.EnumerateArray())
                    {
                        value.Quantity += ReadDecimal(group, "quantity") / 1000m;
                        value.Balance += ReadDecimal(group, "value");
                    }
                }

                actuals[categoryId] = value;
            }

            return actuals;
        }

        // "Add: Purchase in Month PD" (Category 4, Materials): a weekly delta, like Purchase FG's
        // OdooStockValuationLayer, but matched by product code prefix
        // (product_id.default_code =ilike, e.g. "RM%") instead of category name/ID — configurable
        // per row, same as Sale Forecast's name-prefix pattern. "reference =ilike GR%" is a fixed
        // C# convention, not per-row, matching Purchase FG. Quantity is divided by 1000 for Kgs;
        // Baht uses value as-is (see PdPlanActualNonNegatedBahtSources).
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadStockValuationProductCodeActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> productCodePrefixes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var productCodePrefix in productCodePrefixes)
            {
                if (string.IsNullOrWhiteSpace(productCodePrefix))
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    "stock.valuation.layer",
                    new object?[]
                    {
                        new object[] { "product_id.default_code", "=ilike", productCodePrefix },
                        new object[] { "reference", "=ilike", "GR%" },
                        new object[] { "create_date", ">=", Services.Odoo.OdooRpcClient.UtcStart(startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) },
                        new object[] { "create_date", "<=", Services.Odoo.OdooRpcClient.UtcEnd(endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) }
                    },
                    new[] { "quantity:sum", "value:sum" },
                    Array.Empty<string>());

                var value = new SaleForecastActualGroup();
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in result.EnumerateArray())
                    {
                        value.Quantity += ReadDecimal(group, "quantity") / 1000m;
                        value.Balance += ReadDecimal(group, "value");
                    }
                }

                actuals[productCodePrefix] = value;
            }

            return actuals;
        }

        private static bool TryParseMrpMappingCode(
            string mappingCode,
            out string partToken,
            out string valueField)
        {
            const string okSuffix = "_OK_QTY";
            const string ngSuffix = "_NG_QTY";
            var normalized = mappingCode.Trim().ToUpperInvariant();

            if (normalized.EndsWith(okSuffix, StringComparison.Ordinal))
            {
                partToken = normalized[..^okSuffix.Length];
                valueField = "ok_qty";
                return !string.IsNullOrWhiteSpace(partToken);
            }

            if (normalized.EndsWith(ngSuffix, StringComparison.Ordinal))
            {
                partToken = normalized[..^ngSuffix.Length];
                valueField = "ng_qty";
                return !string.IsNullOrWhiteSpace(partToken);
            }

            partToken = string.Empty;
            valueField = string.Empty;
            return false;
        }

        private static string ToOdooProductionStart(DateTime date)
            => date.Date.AddDays(-1).AddHours(17)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        private static string ToOdooProductionEnd(DateTime date)
            => date.Date.AddHours(16).AddMinutes(59).AddSeconds(59)
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}
