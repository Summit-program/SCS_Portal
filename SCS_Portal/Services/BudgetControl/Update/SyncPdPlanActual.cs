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
        public string SyncedAt { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public partial class BudgetControlService
    {
        private sealed class PdPlanActualTarget
        {
            public int ItemId { get; init; }
            public int RowR { get; init; }
            public int ProductCategoryId { get; init; }
            public string Unit { get; init; } = string.Empty;
        }

        private sealed class SaleForecastActualGroup
        {
            public decimal Balance { get; set; }
            public decimal Quantity { get; set; }
        }

        /// <summary>
        /// Pulls Sale Forecast actuals from Odoo once per configured week, stores them in
        /// TrnBudgetWeek, and rolls the four week values into TrnBudgetMonth. Only the two
        /// currently mapped Sale Forecast product categories are written:
        /// 37 = SCS Part and 38 = Trading Part.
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

            var dbCategories = await _s1context.MasBudgetCategory
                .AsNoTracking()
                .ToListAsync();
            var dbItems = await _s1context.MasBudgetItem
                .Where(i => i.budget_item_isactive)
                .ToListAsync();

            var saleCategory = dbCategories.FirstOrDefault(c =>
                c.budget_category_name.Trim().StartsWith("1.", StringComparison.OrdinalIgnoreCase) &&
                c.budget_category_name.Contains("Sale Forecast", StringComparison.OrdinalIgnoreCase));
            if (saleCategory == null)
            {
                response.Message = "Sale Forecast category was not found.";
                return response;
            }

            var productCategoryByItemName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["-SCS Part"] = 37,
                ["-Trading part"] = 38
            };

            var targets = dbItems
                .Where(i => i.budget_category_id == saleCategory.budget_category_id)
                .SelectMany(item => ParseBudgetItemRows(item.budget_item_rows)
                    .Select((row, index) => new { item, row, index }))
                .Where(x => productCategoryByItemName.ContainsKey(x.item.budget_item_name.Trim()) &&
                            (string.Equals(x.row.Unit.Trim(), "Pcs", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(x.row.Unit.Trim(), "Baht", StringComparison.OrdinalIgnoreCase)))
                .Select(x => new PdPlanActualTarget
                {
                    ItemId = x.item.budget_item_id,
                    RowR = x.row.R ?? (x.item.budget_item_id * 100 + x.index),
                    ProductCategoryId = productCategoryByItemName[x.item.budget_item_name.Trim()],
                    Unit = x.row.Unit.Trim()
                })
                .ToList();

            if (targets.Count == 0)
            {
                response.Message = "No Sale Forecast Pcs/Baht rows were found to sync.";
                return response;
            }

            var odoo = BuildOdooClient();
            await odoo.AuthenticateAsync(
                _config["Odoo:Db"] ?? throw new InvalidOperationException("Odoo:Db not configured"),
                _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"),
                _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured"));

            var actualByWeek = new Dictionary<int, Dictionary<int, SaleForecastActualGroup>>();
            foreach (var config in weekConfigs.OrderBy(c => c.WeekNo))
            {
                actualByWeek[config.WeekNo] = await ReadSaleForecastActualAsync(
                    odoo, config.StartDate!.Value, config.EndDate!.Value);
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

            foreach (var target in targets)
            {
                var monthRow = monthByKey[(target.ItemId, target.RowR)];
                var monthWeeks = weeks.Where(w => w.budget_month_id == monthRow.budget_month_id).ToList();

                foreach (var week in monthWeeks)
                {
                    var group = actualByWeek[week.budget_week_no].GetValueOrDefault(target.ProductCategoryId);
                    week.budget_week_actual = string.Equals(target.Unit, "Pcs", StringComparison.OrdinalIgnoreCase)
                        ? group?.Quantity ?? 0
                        : -(group?.Balance ?? 0);
                    week.modified_by = modifierName;
                    week.modified_date = now;
                }

                monthRow.budget_month_actual = monthWeeks.Sum(w => w.budget_week_actual ?? 0);
                monthRow.modified_by = modifierName;
                monthRow.modified_date = now;
            }

            await _s1context.SaveChangesAsync();
            await transaction.CommitAsync();

            response.Success = true;
            response.WeekCount = 4;
            response.UpdatedRowCount = targets.Count;
            response.SyncedAt = now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
            response.Message = $"Sale Forecast Actual synced for 4 weeks ({targets.Count} rows updated).";
            return response;
        }

        private async Task<Dictionary<int, SaleForecastActualGroup>> ReadSaleForecastActualAsync(
            Services.Odoo.OdooRpcClient odoo, DateTime startDate, DateTime endDate)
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
                    new object[] { "date", "<=", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }
                },
                new[] { "balance:sum", "quantity:sum" },
                new[] { "product_category_id" });

            var actuals = new Dictionary<int, SaleForecastActualGroup>();
            if (result.ValueKind != JsonValueKind.Array) return actuals;

            foreach (var group in result.EnumerateArray())
            {
                var categoryId = ReadMany2One(group, "product_category_id").Id;
                if (categoryId is not 37 and not 38) continue;

                if (!actuals.TryGetValue(categoryId, out var value))
                {
                    value = new SaleForecastActualGroup();
                    actuals[categoryId] = value;
                }

                value.Balance += ReadDecimal(group, "balance");
                value.Quantity += ReadDecimal(group, "quantity");
            }

            return actuals;
        }
    }
}
