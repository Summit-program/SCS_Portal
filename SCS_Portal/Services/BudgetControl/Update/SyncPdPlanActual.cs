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
                             r.actual_source_type == PdPlanActualSourceType.OdooMrpProduction) &&
                            (r.budget_item_unit == "Pcs" || r.budget_item_unit == "Baht"))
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

                    week.budget_week_actual = string.Equals(target.Unit, "Pcs", StringComparison.OrdinalIgnoreCase)
                        ? group.Quantity
                        : -group.Balance;
                    week.modified_by = modifierName;
                    week.modified_date = now;
                }

                if (targetUnresolved)
                    unresolvedKeys.Add($"{target.ActualSourceType}:{target.OdooMappingCode}");

                monthRow.budget_month_actual = monthWeeks.Sum(w =>
                    w.budget_week_actual_override ?? w.budget_week_actual ?? 0);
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
