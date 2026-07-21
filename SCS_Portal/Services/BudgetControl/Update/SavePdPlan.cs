using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    // ── Request ───────────────────────────────────────────────────────────────
    public class PdPlanEditItem
    {
        public int R { get; set; }
        /// "o" = Before Revised Plan | "p" = current-period Plan
        public string Field { get; set; } = string.Empty;
        /// "m" = Month Total | "0".."3" = Week 1-4
        public string Tab { get; set; } = string.Empty;
        public decimal? Value { get; set; }
    }

    public class SavePdPlanRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public List<PdPlanEditItem> Items { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        /// <summary>
        /// Saves PD Plan cell edits. Each edit resolves r (worksheet row id) back to its owning
        /// budget_item_id using the same layout GetPdPlanAsync builds, then routes by field:
        ///   - "o" (Before Revised) → TrnBudgetMonth.budget_month_plan, upserted directly.
        ///     Auto-creates the month row (keyed by item + this exact row's R, via
        ///     budget_item_row_r) if this row has never had a plan — so a multi-row item (e.g.
        ///     Pcs + Baht + Price sub-rows) gets one independent value per row, never shared.
        ///   - "p" (current Plan) on a week tab → the week's current TrnBudgetWeekVersion row
        ///     (upsert in place — no per-edit history yet), auto-creating TrnBudgetWeek if
        ///     needed. The Month Total's "p" is always computed (SUM of the four weeks' current
        ///     versions) and is never accepted from the client — edits tagged tab "m" are
        ///     skipped since the UI renders that cell read-only.
        /// After every affected month's weeks are saved, its TrnBudgetMonthVersion is re-synced
        /// from the current week versions, mirroring SyncMonthPlanFromWeeksAsync for OT.
        /// </summary>
        public async Task<(bool success, string message)> SavePdPlanAsync(SavePdPlanRequest request, string employeeId)
        {
            try
            {
                var edits = request?.Items;
                if (edits == null || edits.Count == 0)
                    return (true, "Nothing to save.");

                var year = request!.Year;
                var month = request.Month;

                var dbCategories = await _s1context.MasBudgetCategory
                    .OrderBy(c => c.budget_category_displayorder)
                    .ThenBy(c => c.budget_category_id)
                    .ToListAsync();

                var dbItems = await _s1context.MasBudgetItem
                    .OrderBy(i => i.budget_category_id)
                    .ThenBy(i => i.budget_item_displayorder)
                    .ToListAsync();

                var rowsByR = BuildSectionsFromDb(dbCategories, dbItems, activeOnly: true)
                    .SelectMany(s => s.Rows)
                    .Where(r => r.ParentItemId != null)
                    .GroupBy(r => r.R)
                    .ToDictionary(g => g.Key, g => g.First());

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                var monthByRowR = new Dictionary<int, TrnBudgetMonthModel>();
                var affectedMonthIds = new HashSet<int>();

                foreach (var edit in edits)
                {
                    if (!rowsByR.TryGetValue(edit.R, out var row) || row.ParentItemId == null) continue;
                    if (row.Kind is "spacer" or "sub") continue;
                    if (IsPctUnit(row.Unit) || IsPriceUnit(row.Unit)) continue;
                    if (edit.Field == "p" && edit.Tab == "m") continue; // Month Total Plan is computed, not saved.

                    var itemId = row.ParentItemId.Value;

                    if (!monthByRowR.TryGetValue(row.R, out var monthRow))
                    {
                        monthRow = await _s1context.TrnBudgetMonth
                            .FirstOrDefaultAsync(m => m.budget_item_id == itemId
                                                    && m.budget_item_row_r == row.R
                                                    && m.budget_year == year
                                                    && m.budget_month_no == month
                                                    && m.budget_month_isactive);
                        if (monthRow == null)
                        {
                            monthRow = new TrnBudgetMonthModel
                            {
                                budget_year = year,
                                budget_month_no = month,
                                budget_item_id = itemId,
                                budget_item_row_r = row.R,
                                budget_month_isactive = true,
                                budget_month_isfrozen = false,
                                created_by = modifierName,
                                created_date = now
                            };
                            _s1context.TrnBudgetMonth.Add(monthRow);
                            await _s1context.SaveChangesAsync(); // assign budget_month_id
                        }
                        monthByRowR[row.R] = monthRow;
                    }

                    if (monthRow.budget_month_isfrozen)
                        return (false, "This month is frozen — unfreeze it before changing the plan.");

                    if (edit.Field == "o")
                    {
                        monthRow.budget_month_plan = edit.Value;
                        monthRow.modified_by = modifierName;
                        monthRow.modified_date = now;
                        continue;
                    }

                    if (edit.Field != "p" || !int.TryParse(edit.Tab, out var tabIdx)) continue;
                    var weekNo = tabIdx + 1;
                    if (weekNo is < 1 or > 4) continue;

                    var weekRow = await _s1context.TrnBudgetWeek
                        .FirstOrDefaultAsync(w => w.budget_month_id == monthRow.budget_month_id
                                                && w.budget_week_no == weekNo
                                                && w.budget_week_isactive);
                    if (weekRow == null)
                    {
                        weekRow = new TrnBudgetWeekModel
                        {
                            budget_month_id = monthRow.budget_month_id,
                            budget_week_no = weekNo,
                            budget_week_isactive = true,
                            budget_week_isfrozen = false,
                            created_by = modifierName,
                            created_date = now
                        };
                        _s1context.TrnBudgetWeek.Add(weekRow);
                        await _s1context.SaveChangesAsync(); // assign budget_week_id
                    }

                    if (weekRow.budget_week_isfrozen)
                        return (false, $"Week {weekNo} is frozen — unfreeze it before changing the plan.");

                    await UpsertCurrentWeekVersionAsync(weekRow.budget_week_id, edit.Value, modifierName, now);
                    affectedMonthIds.Add(monthRow.budget_month_id);
                }

                await _s1context.SaveChangesAsync();
                await SyncBudgetMonthVersionFromWeeksAsync(affectedMonthIds.ToList(), modifierName, now);

                return (true, "PD Plan saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private async Task UpsertCurrentWeekVersionAsync(int weekId, decimal? value, string modifierName, DateTime now)
        {
            var current = await _s1context.TrnBudgetWeekVersion
                .FirstOrDefaultAsync(v => v.budget_week_id == weekId && v.budget_week_version_iscurrent);

            if (current == null)
            {
                _s1context.TrnBudgetWeekVersion.Add(new TrnBudgetWeekVersionModel
                {
                    budget_week_id = weekId,
                    budget_week_version_no = 1,
                    budget_week_version_type = "Initial",
                    budget_week_version_plan = value,
                    budget_week_version_iscurrent = true,
                    created_by = modifierName,
                    created_date = now
                });
            }
            else
            {
                current.budget_week_version_plan = value;
                current.modified_by = modifierName;
                current.modified_date = now;
            }
        }

        // ── Sync helper: roll up each week's current version → the month's current version ──
        private async Task SyncBudgetMonthVersionFromWeeksAsync(List<int> monthIds, string modifierName, DateTime now)
        {
            if (monthIds.Count == 0) return;

            var weeks = await _s1context.TrnBudgetWeek
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            var weekIds = weeks.Select(w => w.budget_week_id).ToList();

            var currentWeekVersions = await _s1context.TrnBudgetWeekVersion
                .Where(v => weekIds.Contains(v.budget_week_id) && v.budget_week_version_iscurrent)
                .ToListAsync();

            var currentMonthVersions = await _s1context.TrnBudgetMonthVersion
                .Where(v => monthIds.Contains(v.budget_month_id) && v.budget_month_version_iscurrent)
                .ToListAsync();

            foreach (var monthId in monthIds)
            {
                var sum = weeks.Where(w => w.budget_month_id == monthId)
                    .Sum(w => currentWeekVersions.FirstOrDefault(v => v.budget_week_id == w.budget_week_id)?.budget_week_version_plan ?? 0);

                var monthVersion = currentMonthVersions.FirstOrDefault(v => v.budget_month_id == monthId);
                if (monthVersion == null)
                {
                    _s1context.TrnBudgetMonthVersion.Add(new TrnBudgetMonthVersionModel
                    {
                        budget_month_id = monthId,
                        budget_month_version_no = 1,
                        budget_month_version_type = "Initial",
                        budget_month_version_plan = sum,
                        budget_month_version_iscurrent = true,
                        created_by = modifierName,
                        created_date = now
                    });
                }
                else
                {
                    monthVersion.budget_month_version_plan = sum;
                    monthVersion.modified_by = modifierName;
                    monthVersion.modified_date = now;
                }
            }

            await _s1context.SaveChangesAsync();
        }

        // Mirrors the client's util.isPct()/util.isPrice() (PDPlan.cshtml) so a Price/Cost or
        // %-unit row can never be saved as a Plan figure server-side either.
        private static bool IsPctUnit(string unit) => unit == "%NG" || unit.Contains('%');
        private static bool IsPriceUnit(string unit) => unit.StartsWith("Price", StringComparison.Ordinal) || unit.StartsWith("Cost", StringComparison.Ordinal);
    }
}
