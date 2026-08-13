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

        /// <summary>
        /// Rows whose code-side default (PdPlanActualSourceDefaults) could not be applied because
        /// the worksheet address it names no longer resolves to a row of the expected unit. Empty
        /// on a healthy database. Surfaced so worksheet drift is visible instead of silently
        /// costing the row its Actual.
        /// </summary>
        public List<string> ConfigWarnings { get; set; } = new();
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

            /// <summary>
            /// Set only by sources that already know the final figure in the row's own unit
            /// (OdooMrpRawMaterial, whose metrics span Kgs/Pcs/Baht). When set it wins over the
            /// Balance/Quantity-by-unit rule the other sources rely on.
            /// </summary>
            public decimal? Value { get; set; }
        }

        /// <summary>
        /// Pulls configured Odoo actual sources once per configured week, stores them in
        /// TrnBudgetWeek, and rolls the four week values into TrnBudgetMonth. The source
        /// is selected by MasBudgetItemRow.actual_source_type and MasBudgetItemRowMapping.
        /// </summary>
        /// <remarks>
        /// The sync fires roughly 30 Odoo calls (up to seven source types × four weeks), and a
        /// slow one can come back as an HTML gateway-timeout page, an Odoo error page or the
        /// login page instead of JSON. The shared RPC client parses the body as JSON either way,
        /// so that surfaces as the raw "'&lt;' is an invalid start of a value" — a message that
        /// names neither Odoo nor the sync. Translate it here, where the operation is known.
        /// Odoo is read before anything is written, so a failure at that point saves nothing.
        /// </remarks>
        public async Task<PdPlanActualSyncResponse> SyncPdPlanActualAsync(
            int year, int month, string employeeId)
        {
            try
            {
                return await RunPdPlanActualSyncAsync(year, month, employeeId);
            }
            catch (JsonException)
            {
                return new PdPlanActualSyncResponse
                {
                    Year = year,
                    Month = month,
                    Message = "Odoo did not answer with JSON — usually a gateway timeout on one of " +
                              "the week queries, or an Odoo error/login page. Nothing was saved; " +
                              "try the sync again."
                };
            }
        }

        private async Task<PdPlanActualSyncResponse> RunPdPlanActualSyncAsync(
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
                             r.actual_source_type == PdPlanActualSourceType.OdooMrpProductionLogNote ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationLayer ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationUsage ||
                             r.actual_source_type == PdPlanActualSourceType.OdooImportCharge ||
                             r.actual_source_type == PdPlanActualSourceType.OdooImportChargeNeg ||
                             r.actual_source_type == PdPlanActualSourceType.OdooMoveLineAccountCode ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationBeginningBalance ||
                             r.actual_source_type == PdPlanActualSourceType.OdooStockValuationProductCode ||
                             r.actual_source_type == PdPlanActualSourceType.OdooMrpRawMaterial) &&
                            (r.budget_item_unit == "Pcs" || r.budget_item_unit == "Baht" || r.budget_item_unit == "Kgs"))
                .ToListAsync();

            // Most of these source types are single-value — never more than one row per
            // budget_item_row_id — so joining is a no-op for them. OdooStockValuationLayer/
            // OdooStockValuationUsage are the exception: a Tooling row can span more than one
            // category, stored as one MasBudgetItemRowMapping row per category ID — joined back
            // into a single comma-separated string here so BuildStockValuationCategoryFilter's
            // existing comma-split parsing (SyncPdPlanActual.cs) handles both shapes identically.
            var rowIds = dbRows.Select(r => r.budget_item_row_id).ToList();
            var mappingCodeByRowId = (await _s1context.MasBudgetItemRowMapping
                    .AsNoTracking()
                    .Where(m => rowIds.Contains(m.budget_item_row_id))
                    .ToListAsync())
                .GroupBy(m => m.budget_item_row_id)
                .ToDictionary(g => g.Key, g => string.Join(",", g.Select(m => m.mapping_code)));

            var targets = dbRows
                .Where(r => mappingCodeByRowId.ContainsKey(r.budget_item_row_id))
                .Select(r => new PdPlanActualTarget
                {
                    ItemId = r.budget_item_id,
                    RowR = WorksheetRowR(r),
                    ActualSourceType = r.actual_source_type!.Trim(),
                    OdooMappingCode = mappingCodeByRowId[r.budget_item_row_id].Trim(),
                    Unit = r.budget_item_unit.Trim()
                })
                .ToList();

            targets.AddRange(await BuildPdPlanDefaultTargetsAsync(response.ConfigWarnings));

            if (targets.Count == 0)
            {
                response.Message = "No mapped Odoo Pcs/Baht/Kgs rows were found to sync.";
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
            var mrpLogNoteMappings = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooMrpProductionLogNote, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var stockValuationCategoryNames = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooStockValuationLayer, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var stockValuationUsageCategoryNames = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooStockValuationUsage, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var importChargeFgCodes = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooImportCharge, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var importChargeNegCodes = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooImportChargeNeg, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.OdooMappingCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var moveLineAccountCodeLists = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooMoveLineAccountCode, StringComparison.OrdinalIgnoreCase))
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
            var rawMaterialMappings = targets
                .Where(t => string.Equals(t.ActualSourceType,
                    PdPlanActualSourceType.OdooMrpRawMaterial, StringComparison.OrdinalIgnoreCase))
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

                if (mrpLogNoteMappings.Length > 0)
                {
                    var logNoteActuals = await ReadMrpProductionLogNoteActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, mrpLogNoteMappings);
                    foreach (var actual in logNoteActuals)
                    {
                        weekActuals[$"OdooMrpProductionLogNote:{actual.Key}"] = actual.Value;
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

                if (stockValuationUsageCategoryNames.Length > 0)
                {
                    var stockValuationUsageActuals = await ReadStockValuationUsageActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, stockValuationUsageCategoryNames);
                    foreach (var actual in stockValuationUsageActuals)
                    {
                        weekActuals[$"OdooStockValuationUsage:{actual.Key}"] = actual.Value;
                    }
                }

                if (importChargeFgCodes.Length > 0)
                {
                    var importChargeFgActuals = await ReadImportChargeFgActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, importChargeFgCodes);
                    foreach (var actual in importChargeFgActuals)
                    {
                        weekActuals[$"OdooImportCharge:{actual.Key}"] = actual.Value;
                    }
                }

                if (importChargeNegCodes.Length > 0)
                {
                    var importChargeNegActuals = await ReadImportChargeFgActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, importChargeNegCodes);
                    foreach (var actual in importChargeNegActuals)
                    {
                        weekActuals[$"OdooImportChargeNeg:{actual.Key}"] = actual.Value;
                    }
                }

                if (moveLineAccountCodeLists.Length > 0)
                {
                    var moveLineAccountActuals = await ReadMoveLineAccountCodeActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, moveLineAccountCodeLists);
                    foreach (var actual in moveLineAccountActuals)
                    {
                        weekActuals[$"OdooMoveLineAccountCode:{actual.Key}"] = actual.Value;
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

                if (rawMaterialMappings.Length > 0)
                {
                    var rawActuals = await ReadMrpRawMaterialActualAsync(
                        odoo, config.StartDate!.Value, config.EndDate!.Value, rawMaterialMappings);
                    foreach (var actual in rawActuals)
                    {
                        weekActuals[$"OdooMrpRawMaterial:{actual.Key}"] = actual.Value;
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

                    // group.Value, when set, wins outright — used by sources (OdooMrpRawMaterial)
                    // that already compute the final figure in the row's own unit themselves.
                    // Otherwise: Baht sign differs by source — Sale Forecast's Balance is an
                    // accounting credit that needs flipping to read positive; sources in
                    // PdPlanActualNonNegatedBahtSources are already a positive cost figure and
                    // must not be negated. Every non-Baht unit (Pcs, Kgs, ...) uses Quantity —
                    // checked as "not Baht" rather than an allowlist of exactly "Pcs", so Kgs
                    // (Beginning raw material) is handled the same way without another branch.
                    var isNonNegatedBaht = PdPlanActualNonNegatedBahtSources.Contains(
                        target.ActualSourceType, StringComparer.OrdinalIgnoreCase);
                    week.budget_week_actual = group.Value
                        ?? (string.Equals(target.Unit, "Baht", StringComparison.OrdinalIgnoreCase)
                            ? (isNonNegatedBaht ? group.Balance : -group.Balance)
                            : group.Quantity);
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
            // Config drift can't fail the sync — the rows that did resolve are already saved — but
            // it must not be silent either, or a row simply stops carrying an Actual with nothing
            // on screen to say why.
            if (response.ConfigWarnings.Count > 0)
                response.Message += $" {response.ConfigWarnings.Count} row default(s) skipped: {string.Join(" ", response.ConfigWarnings)}";
            return response;
        }

        /// <summary>
        /// Turns the code-side defaults into sync targets for every row the database has not wired
        /// up itself. A row that carries its own MasBudgetItemRowMapping is left exactly as it was
        /// — the database always wins, so Accounting's UI edits and any existing seed both survive
        /// untouched, and this only fills the gap left by a database that never had the seed run.
        /// </summary>
        /// <remarks>
        /// The default is applied only when the addressed row is active, not calculated, and
        /// carries the unit the default expects. That last check is what keeps a worksheet edit
        /// from quietly re-pointing a default at some unrelated row: a mismatch is reported through
        /// <see cref="PdPlanActualSyncResponse.ConfigWarnings"/> instead of being pulled.
        ///
        /// Known limitation — a defaulted row cannot be switched off from the UI. "The database
        /// wins" is read as "the row has a mapping of its own", so re-pointing a row at a GL source
        /// suppresses its default, but clearing that mapping again does not disable the pull, it
        /// restores the default. Switching a row off for good means removing its entry from
        /// PdPlanActualSourceDefaults. Telling "never configured" apart from "deliberately off"
        /// would need a third state the column does not have today.
        /// </remarks>
        private async Task<List<PdPlanActualTarget>> BuildPdPlanDefaultTargetsAsync(
            List<string> configWarnings)
        {
            var itemIds = PdPlanActualSourceDefaults.Select(d => d.ItemId).Distinct().ToList();
            var candidateRows = await _s1context.MasBudgetItemRow
                .AsNoTracking()
                .Where(r => itemIds.Contains(r.budget_item_id) &&
                            r.budget_item_row_isactive &&
                            !r.budget_item_iscalculated)
                .ToListAsync();

            // "The database wins" has to be asked of the mapping table itself, not of the targets
            // already built: those come from rows filtered to the Odoo source types, so a row an
            // operator re-pointed at ExpenseGlAccountCode or ExpenseGlGroup — the only two the
            // mapping editor offers — is absent from them, and reading the answer off that list
            // would apply the code default straight over their choice.
            var candidateRowIds = candidateRows.Select(r => r.budget_item_row_id).ToList();
            var mappedRowIds = (await _s1context.MasBudgetItemRowMapping
                    .AsNoTracking()
                    .Where(m => candidateRowIds.Contains(m.budget_item_row_id))
                    .Select(m => m.budget_item_row_id)
                    .ToListAsync())
                .ToHashSet();

            var targets = new List<PdPlanActualTarget>();
            foreach (var def in PdPlanActualSourceDefaults)
            {
                var row = FindWorksheetRow(candidateRows, def.ItemId, def.RowR);

                if (row == null)
                {
                    configWarnings.Add(
                        $"item {def.ItemId} / R{def.RowR}: no active row at this address — " +
                        $"{def.SourceType} default not applied.");
                    continue;
                }

                if (!string.Equals(row.budget_item_unit.Trim(), def.Unit, StringComparison.OrdinalIgnoreCase))
                {
                    configWarnings.Add(
                        $"item {def.ItemId} / R{def.RowR}: expected unit \"{def.Unit}\" but the row " +
                        $"is \"{row.budget_item_unit.Trim()}\" — {def.SourceType} default not applied.");
                    continue;
                }

                if (mappedRowIds.Contains(row.budget_item_row_id))
                    continue;

                targets.Add(new PdPlanActualTarget
                {
                    ItemId = def.ItemId,
                    RowR = def.RowR,
                    ActualSourceType = def.SourceType,
                    // Same comma-joined shape the database loader produces, so every reader's
                    // existing parsing handles a defaulted row and a mapped row identically.
                    OdooMappingCode = string.Join(",", def.Codes),
                    Unit = def.Unit
                });
            }

            return targets;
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

        /// <summary>
        /// "3.6 Plan Rework": the same name/origin MO population as ReadMrpProductionActualAsync,
        /// narrowed to the runs whose log_note carries a keyword ("งานล้าง"). The NG reason_id
        /// filter that OdooMrpProduction applies to its _NG_QTY code is deliberately absent —
        /// every NG piece on a rework run counts.
        /// </summary>
        /// <remarks>
        /// These MOs are a subset of the plain FI population, so their figures are already inside
        /// the "3.5 PD-Plan (FI)" / "NG FI" actuals. PDPlan.cshtml's deriveSection3 subtracts them
        /// back out (FI Pcs = FI Pcs - Rework Pcs - Hold Pcs, NG FI likewise), which is what makes
        /// this a deduction rather than a double count.
        /// </remarks>
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadMrpProductionLogNoteActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> mappingCodes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var mappingCode in mappingCodes)
            {
                if (!TryParseMrpLogNoteMappingCode(mappingCode, out var partToken, out var logNote, out var valueField))
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    "mrp.production",
                    new object?[]
                    {
                        new object[] { "state", "=", "done" },
                        new object[] { "date_finished", ">=", ToOdooProductionStart(startDate) },
                        new object[] { "date_finished", "<=", ToOdooProductionEnd(endDate) },
                        new object[] { "log_note", "ilike", logNote },
                        "|",
                        new object[] { "name", "ilike", partToken },
                        new object[] { "origin", "ilike", partToken }
                    },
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

        // mapping_code is either a category name (categ_id.name =ilike, case-insensitive exact
        // match — the original Purchase FG convention, one category) or a comma-separated list of
        // numeric category IDs (categ_id in [...] — added for 6.1 Tooling, which spans more than
        // one category). Detected by whether every comma-split part parses as an int. Shared by
        // both the GR-receipt and non-GR-usage stock valuation readers below.
        private static object[] BuildStockValuationCategoryFilter(string categoryCode)
        {
            var parts = categoryCode.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var categoryIds = parts.Select(p => int.TryParse(p, out var id) ? id : (int?)null).ToList();
            var isIdList = categoryIds.Count > 0 && categoryIds.All(id => id.HasValue);

            return isIdList
                ? new object[] { "categ_id", "in", categoryIds.Select(id => id!.Value).ToArray() }
                : new object[] { "categ_id.name", "=ilike", categoryCode };
        }

        // Purchase FG / Tooling: goods-receipt stock valuation for a configured product category.
        // "reference =ilike GR%" and the create_date plain-date range are fixed conventions for
        // this source type (not per-row configurable) — same pattern as Sale Forecast's hardcoded
        // account_id/journal filters. Unlike Sale Forecast's Balance, this value is already a
        // positive purchase cost and must not be negated (see PdPlanActualNonNegatedBahtSources).
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadStockValuationActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> categoryNames)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var categoryCode in categoryNames)
            {
                if (string.IsNullOrWhiteSpace(categoryCode))
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    "stock.valuation.layer",
                    new object?[]
                    {
                        BuildStockValuationCategoryFilter(categoryCode),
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

                actuals[categoryCode] = value;
            }

            return actuals;
        }

        // "6.1 Tooling - Less: Used in Month": same category filter as
        // ReadStockValuationActualAsync (usually the same categ_id list), but the opposite
        // reference filter — "not like GR" (non-goods-receipt stock moves, i.e. usage/consumption)
        // instead of "=ilike GR%" (goods receipts). Explicit user-supplied domain, kept verbatim —
        // "not like" with no wildcard, not "=ilike"/"not ilike", matching what was given. Also a
        // positive-cost figure, not negated (see PdPlanActualNonNegatedBahtSources).
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadStockValuationUsageActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> categoryNames)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var categoryCode in categoryNames)
            {
                if (string.IsNullOrWhiteSpace(categoryCode))
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    "stock.valuation.layer",
                    new object?[]
                    {
                        BuildStockValuationCategoryFilter(categoryCode),
                        new object[] { "reference", "not like", "GR" },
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

                actuals[categoryCode] = value;
            }

            return actuals;
        }

        // GL 65600 "Import expenses" — shared by "2. Purchase FG" and "6.1 Stock Tool". Account
        // code is a fixed C# constant (both items post to the same GL), but the name prefix is now
        // per-row via MasBudgetItemRowMapping.mapping_code (looked up here, not passed through
        // verbatim, so existing rows using the old bare "ImportChargeFG" label keep working).
        // One Odoo query per distinct mapping code. Baht-only; no quantity/Pcs component.
        private static readonly Dictionary<string, string> ImportChargeNamePrefixByMappingCode =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["ImportChargeFG"] = "Import Charge FG%",
                ["ImportChargeTool"] = "Import Charge Tool%",
            };

        // Weekly GL actual for PD Plan 5.1: account.move.line balance for one or more GL account
        // codes over the week's range. mapping_code carries the codes — one MasBudgetItemRowMapping
        // row per code, joined comma-separated by the loader, same shape as the stock-valuation
        // category IDs. Company-wide with no cost-center filter, matching the monthly
        // ExpenseGlAccountCode path. No partner_id condition, so this type must not be reused for
        // the RequirePartner accounts in MoveLineOnlyAccountConfig (12100/12201). An expense debit
        // balance is already positive — see PdPlanActualNonNegatedBahtSources.
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadMoveLineAccountCodeActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> accountCodeLists)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (var codeList in accountCodeLists)
            {
                var codes = codeList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (codes.Length == 0)
                {
                    continue;
                }

                var result = await odoo.ReadGroupAsync(
                    "account.move.line",
                    new object?[]
                    {
                        new object[] { "parent_state", "=", "posted" },
                        new object[] { "account_id.code", "in", codes },
                        new object[] { "date", ">=", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                        new object[] { "date", "<=", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }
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

                actuals[codeList] = value;
            }

            return actuals;
        }

        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadImportChargeFgActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> mappingCodes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (var mappingCode in mappingCodes)
            {
                // Known keys (ImportChargeFG/ImportChargeTool) keep their legacy English prefix;
                // anything else is used as the literal =ilike prefix, so a row can carry the real
                // Odoo line name — including Thai — in mapping_code. Same convention as
                // OdooInvoiceLineNamePrefix rows, which store "[PT-%" / "[FG-%" verbatim.
                if (!ImportChargeNamePrefixByMappingCode.TryGetValue(mappingCode, out var namePrefix))
                {
                    namePrefix = mappingCode;
                }

                var result = await odoo.ReadGroupAsync(
                    "account.move.line",
                    new object?[]
                    {
                        new object[] { "parent_state", "=", "posted" },
                        new object[] { "account_id.code", "in", new[] { "65600" } },
                        new object[] { "date", ">=", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                        new object[] { "date", "<=", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                        new object[] { "name", "=ilike", namePrefix }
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

        /// <summary>
        /// FM actuals, keyed off the MO's raw components (product_id ilike "RM-") rather than its
        /// name/origin. All four metrics come from one search_read per raw-material token because
        /// material_use_qty and scrap_qty are computed, not stored — read_group refuses them with
        /// "Cannot convert mrp.production.scrap_qty to SQL because it is not stored".
        /// </summary>
        private async Task<Dictionary<string, SaleForecastActualGroup>> ReadMrpRawMaterialActualAsync(
            Services.Odoo.OdooRpcClient odoo,
            DateTime startDate,
            DateTime endDate,
            IReadOnlyCollection<string> mappingCodes)
        {
            var actuals = new Dictionary<string, SaleForecastActualGroup>(
                StringComparer.OrdinalIgnoreCase);

            // Several rows (PD output / Setup / NG / Baht) normally share one token, so the MOs are
            // fetched once per distinct token and every metric is derived from that one population.
            var codesByToken = new Dictionary<string, List<(string Code, string Metric)>>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var mappingCode in mappingCodes)
            {
                if (!TryParseMrpRawMaterialMappingCode(mappingCode, out var token, out var metric))
                    continue;

                if (!codesByToken.TryGetValue(token, out var list))
                {
                    list = new List<(string, string)>();
                    codesByToken[token] = list;
                }
                list.Add((mappingCode, metric));
            }

            foreach (var (token, codes) in codesByToken)
            {
                var result = await odoo.SearchReadAsync(
                    "mrp.production",
                    new object?[]
                    {
                        new object[] { "state", "=", "done" },
                        new object[] { "date_finished", ">=", ToOdooProductionStart(startDate) },
                        new object[] { "date_finished", "<=", ToOdooProductionEnd(endDate) },
                        new object[] { "move_raw_ids.product_id", "ilike", token }
                    },
                    new[]
                    {
                        "material_use_qty", "scrap_qty", "setup_qty", "ng_qty", "qty_produced",
                        "material_value", "material_setup_scrap_value"
                    });

                decimal materialUseQty = 0, scrapQty = 0, setupQty = 0, ngQty = 0, qtyProduced = 0;
                decimal materialValue = 0, scrapValue = 0;
                if (result.ValueKind == JsonValueKind.Array)
                {
                    foreach (var record in result.EnumerateArray())
                    {
                        materialUseQty += ReadDecimal(record, "material_use_qty");
                        scrapQty += ReadDecimal(record, "scrap_qty");
                        setupQty += ReadDecimal(record, "setup_qty");
                        ngQty += ReadDecimal(record, "ng_qty");
                        qtyProduced += ReadDecimal(record, "qty_produced");
                        materialValue += ReadDecimal(record, "material_value");
                        scrapValue += ReadDecimal(record, "material_setup_scrap_value");
                    }
                }

                foreach (var (code, metric) in codes)
                {
                    // Odoo holds these weights in grams; the PD Plan rows are Kgs.
                    var value = metric switch
                    {
                        RawMaterialMetric.PdOutputKg => (materialUseQty + scrapQty) / 1000m,
                        RawMaterialMetric.SetupKg => setupQty / 1000m,
                        RawMaterialMetric.NgQty => ngQty,
                        RawMaterialMetric.TotalUsedPcs => qtyProduced,
                        RawMaterialMetric.ValueBaht => materialValue + scrapValue,
                        _ => 0m
                    };

                    actuals[code] = new SaleForecastActualGroup { Value = value };
                }
            }

            return actuals;
        }

        private static class RawMaterialMetric
        {
            public const string PdOutputKg = "_PD_OUT_KG";
            public const string SetupKg = "_SETUP_KG";
            public const string NgQty = "_NG_QTY";

            /// <summary>
            /// "Total used (Good+Setup)" in Pcs — plain qty_produced, NG not added. Verified
            /// against the June workbook ('Support 2026-06 Budget.xlsx', sheet "PD  Plan"):
            /// week 2 (8-14 Jun) qty_produced is 16,278,768, matching cell BN29 exactly, and the
            /// four week cells sum to 60,507,823 = qty_produced over the whole month.
            /// </summary>
            public const string TotalUsedPcs = "_TOTAL_USED_PCS";
            public const string ValueBaht = "_VALUE_BAHT";
        }

        /// <summary>
        /// Splits "&lt;token&gt;&lt;metric&gt;" (e.g. "RM-_PD_OUT_KG") into the raw-material product
        /// prefix and the metric suffix. Keeping the token in the mapping code means a second
        /// product family (EN, …) is a data row, not a code change.
        /// </summary>
        private static bool TryParseMrpRawMaterialMappingCode(
            string mappingCode,
            out string token,
            out string metric)
        {
            var normalized = mappingCode.Trim().ToUpperInvariant();
            var metrics = new[]
            {
                RawMaterialMetric.PdOutputKg, RawMaterialMetric.SetupKg,
                RawMaterialMetric.ValueBaht, RawMaterialMetric.TotalUsedPcs,
                RawMaterialMetric.NgQty
            };

            foreach (var candidate in metrics)
            {
                if (!normalized.EndsWith(candidate, StringComparison.Ordinal))
                    continue;

                token = normalized[..^candidate.Length];
                metric = candidate;
                return !string.IsNullOrWhiteSpace(token);
            }

            token = string.Empty;
            metric = string.Empty;
            return false;
        }

        /// <summary>
        /// Splits "&lt;token&gt;|&lt;logNote&gt;|&lt;metric&gt;" (e.g. "FI|งานล้าง|OK_QTY") into the
        /// name/origin token, the log_note keyword and the summed field. Pipe-delimited rather
        /// than suffix-parsed like TryParseMrpMappingCode because the keyword is free Thai text
        /// that can contain spaces, and only the metric part is case-folded — Odoo's ilike is
        /// case-insensitive anyway, so the keyword is passed through exactly as configured.
        /// </summary>
        private static bool TryParseMrpLogNoteMappingCode(
            string mappingCode,
            out string partToken,
            out string logNote,
            out string valueField)
        {
            partToken = string.Empty;
            logNote = string.Empty;
            valueField = string.Empty;

            var parts = mappingCode.Split('|');
            if (parts.Length != 3)
                return false;

            var token = parts[0].Trim();
            var note = parts[1].Trim();
            var metric = parts[2].Trim().ToUpperInvariant();

            var field = metric switch
            {
                "OK_QTY" => "ok_qty",
                "NG_QTY" => "ng_qty",
                _ => string.Empty
            };

            if (string.IsNullOrWhiteSpace(token) ||
                string.IsNullOrWhiteSpace(note) ||
                string.IsNullOrEmpty(field))
                return false;

            partToken = token;
            logNote = note;
            valueField = field;
            return true;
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
