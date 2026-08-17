using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Helpers;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    // ── Request ───────────────────────────────────────────────────────────────
    public class PdPlanEditItem
    {
        public int BudgetItemId { get; set; }
        public int R { get; set; }
        /// "o" = Before Revised Plan | "p" = current-period Plan
                public string Field { get; set; } = string.Empty;
        /// "m" = Month Total | "0".."3" = Week 1-4
        public string Tab { get; set; } = string.Empty;
        public decimal? Value { get; set; }
    }

    public class PdPlanCommentEditItem
    {
        public int BudgetItemId { get; set; }
        public int R { get; set; }
        /// "m" = Month Total | "0".."3" = Week 1-4
        public string Tab { get; set; } = string.Empty;
        public string? Remark { get; set; }
    }

    public class SavePdPlanRequest
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public List<PdPlanEditItem> Items { get; set; } = new();
        public List<PdPlanCommentEditItem> Comments { get; set; } = new();
    }

    public partial class PdPlanService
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
        public async Task<(bool success, string message)> SavePdPlanAsync(
            SavePdPlanRequest request,
            string employeeId,
            bool canEditAllDepts = false)
        {
            try
            {
                var edits = request?.Items ?? new List<PdPlanEditItem>();
                var comments = request?.Comments ?? new List<PdPlanCommentEditItem>();
                if (edits.Count == 0 && comments.Count == 0)
                    return (true, "Nothing to save.");

                await using var transaction = await _s1context.Database.BeginTransactionAsync();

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

                var categoryById = dbCategories.ToDictionary(c => c.budget_category_id);
                var itemById = dbItems.ToDictionary(i => i.budget_item_id);
                var (personDeptCode, _, _) = await _scope.GetPersonDeptCodeAsync(employeeId);
                var normalizedDeptCode = DeptCodeHelper.Strip(personDeptCode);
                var itemEditDepartments = await GetPdPlanItemEditDepartmentsAsync();
                var rowConfigsByItemId = await GetPdPlanRowConfigsAsync(dbItems);

                var rowsByKey = BuildSectionsFromDb(dbCategories, dbItems, rowConfigsByItemId, activeOnly: true)
                    .SelectMany(s => s.Rows)
                    .Where(r => r.ParentItemId != null)
                    .GroupBy(r => (ItemId: r.ParentItemId!.Value, RowR: r.R))
                    .ToDictionary(g => g.Key, g => g.First());

                if (edits.Any(e => e.BudgetItemId <= 0 || e.R <= 0))
                    return (false, "One or more PD Plan rows have an invalid identity.");

                // Asked once for the whole period, before any row is touched. The per-row guards
                // further down read budget_month_isfrozen off the row GetOrCreateBudgetMonthAsync
                // returns — and when the cell was still blank at freeze time there is no row, so
                // it creates one with isfrozen = false and the guard reads its own default and
                // passes. FreezePdPlanAsync only flips the flag on rows that already exist, so
                // every cell left empty at close stayed writable afterwards. The period-level
                // answer does not have that hole, and it is the same check SyncPdPlanActualAsync,
                // SaveBudgetWeekConfigAsync and GetPdPlanAsync already use.
                //
                // Comments are deliberately exempt (see the block above the comment loop below):
                // freezing locks the numbers, not the explanation of them.
                if (edits.Count > 0 && await IsBudgetMonthFrozenAsync(year, month))
                    return (false, "This month is frozen — unfreeze it before changing the plan.");

                if (comments.Any(c => c.BudgetItemId <= 0 || c.R <= 0 ||
                                     c.Tab is not ("m" or "cmp" or "0" or "1" or "2" or "3")))
                    return (false, "One or more PD Plan comments have an invalid identity.");

                if (comments.Any(c => (c.Remark?.Trim().Length ?? 0) > 255))
                    return (false, "PD Plan comments cannot exceed 255 characters.");

                if (comments.GroupBy(c => (c.BudgetItemId, c.R, c.Tab)).Any(g => g.Count() > 1))
                    return (false, "The PD Plan request contains duplicate comments.");

                var commentsByKey = comments.ToDictionary(
                    c => (c.BudgetItemId, c.R, c.Tab),
                    c => c.Remark?.Trim());

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                var monthByRowKey = new Dictionary<(int ItemId, int RowR), TrnBudgetMonthModel>();
                var affectedMonthIds = new HashSet<int>();
                var affectedPlanMonthIds = new HashSet<int>();
                var handledCommentKeys = new HashSet<(int ItemId, int RowR, string Tab)>();
                var monthRemarkEdits = new Dictionary<int, string?>();

                foreach (var edit in edits)
                {
                    if (!rowsByKey.TryGetValue((edit.BudgetItemId, edit.R), out var row) || row.ParentItemId == null)
                        return (false, "One or more PD Plan rows do not match the current layout.");
                    if (!itemById.TryGetValue(edit.BudgetItemId, out var item) ||
                        !categoryById.TryGetValue(item.budget_category_id, out var category) ||
                        (!canEditAllDepts && !CanEditPdPlanItem(item, category, normalizedDeptCode, itemEditDepartments)))
                        return (false, "You do not have permission to edit this PD Plan category.");
                    if (row.Kind is "spacer" or "sub") continue;
                    if (IsPctUnit(row.Unit) || IsPriceUnit(row.Unit)) continue;

                    if (edit.Field == "a")
                    {
                        if (edit.Tab is not ("0" or "1" or "2" or "3"))
                            return (false, "Actual corrections must be saved from a Week 1-4 tab.");

                        var actualMonthRow = await GetOrCreateBudgetMonthAsync(
                            itemId: row.ParentItemId.Value,
                            rowR: row.R,
                            year,
                            month,
                            modifierName,
                            now,
                            monthByRowKey);
                        if (actualMonthRow.budget_month_isfrozen)
                            return (false, "This month is frozen — unfreeze it before correcting Actual.");

                        var actualWeekNo = int.Parse(edit.Tab) + 1;
                        var actualWeekRow = await GetOrCreateBudgetWeekAsync(actualMonthRow, actualWeekNo, modifierName, now);
                        if (actualWeekRow.budget_week_isfrozen)
                            return (false, $"Week {actualWeekNo} is frozen — unfreeze it before correcting Actual.");

                        actualWeekRow.budget_week_actual_override = edit.Value;
                        actualWeekRow.modified_by = modifierName;
                        actualWeekRow.modified_date = now;
                        affectedMonthIds.Add(actualMonthRow.budget_month_id);
                        continue;
                    }
                    if (edit.Field == "p" && edit.Tab == "m") continue; // Month Total Plan is computed, not saved.

                    var itemId = row.ParentItemId.Value;

                    var monthRow = await GetOrCreateBudgetMonthAsync(
                        itemId, row.R, year, month, modifierName, now, monthByRowKey);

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

                    var weekRow = await GetOrCreateBudgetWeekAsync(monthRow, weekNo, modifierName, now);

                    if (weekRow.budget_week_isfrozen)
                        return (false, $"Week {weekNo} is frozen — unfreeze it before changing the plan.");

                    var weekCommentKey = (itemId, row.R, edit.Tab);
                    var hasWeekRemarkEdit = commentsByKey.TryGetValue(weekCommentKey, out var weekRemark);
                    await UpsertCurrentWeekVersionAsync(
                        weekRow.budget_week_id, edit.Value, hasWeekRemarkEdit, weekRemark, modifierName, now);
                    if (hasWeekRemarkEdit)
                        handledCommentKeys.Add(weekCommentKey);
                    affectedPlanMonthIds.Add(monthRow.budget_month_id);
                }

                // Comments are deliberately outside both gates the figure edits above sit behind:
                //   · No CanEditPdPlanItem check — the department gate owns the *figures*. A
                //     comment is commentary, and any department may leave one on any category
                //     (PDPlan.cshtml renders the box for everyone to match).
                //   · No frozen check — a closed month is exactly when the explanation gets
                //     written, so the remark stays writable after the freeze even though every
                //     figure on the same row is locked.
                foreach (var comment in comments)
                {
                    var commentKey = (comment.BudgetItemId, comment.R, comment.Tab);
                    if (handledCommentKeys.Contains(commentKey)) continue;
                    if (!rowsByKey.TryGetValue((comment.BudgetItemId, comment.R), out var row) || row.ParentItemId == null)
                        return (false, "One or more PD Plan comments do not match the current layout.");
                    if (!itemById.ContainsKey(comment.BudgetItemId))
                        return (false, "One or more PD Plan comments do not match the current layout.");
                    if (row.Kind is "spacer" or "sub") continue;

                    var monthRow = await GetOrCreateBudgetMonthAsync(
                        row.ParentItemId.Value, row.R, year, month, modifierName, now, monthByRowKey);

                    var remark = commentsByKey[commentKey];
                    if (comment.Tab == "m")
                    {
                        monthRemarkEdits[monthRow.budget_month_id] = remark;
                        affectedPlanMonthIds.Add(monthRow.budget_month_id);
                        continue;
                    }

                    // "This Month vs Last Month" explains the month against the previous one, so
                    // it sits on the month row and is untouched by a plan revision — no version
                    // upsert, and nothing for SyncBudgetMonthVersionFromWeeksAsync to carry.
                    if (comment.Tab == "cmp")
                    {
                        monthRow.budget_month_remark_compare = remark;
                        monthRow.modified_by = modifierName;
                        monthRow.modified_date = now;
                        continue;
                    }

                    var weekNo = int.Parse(comment.Tab) + 1;
                    var weekRow = await GetOrCreateBudgetWeekAsync(monthRow, weekNo, modifierName, now);

                    var currentWeekPlan = await _s1context.TrnBudgetWeekVersion
                        .Where(v => v.budget_week_id == weekRow.budget_week_id && v.budget_week_version_iscurrent)
                        .Select(v => v.budget_week_version_plan)
                        .FirstOrDefaultAsync();
                    await UpsertCurrentWeekVersionAsync(
                        weekRow.budget_week_id, currentWeekPlan, true, remark, modifierName, now);
                    affectedPlanMonthIds.Add(monthRow.budget_month_id);
                }

                await _s1context.SaveChangesAsync();
                await SyncBudgetMonthActualFromWeeksAsync(affectedMonthIds.ToList(), modifierName, now);
                await SyncBudgetMonthVersionFromWeeksAsync(
                    affectedPlanMonthIds.ToList(), modifierName, now, monthRemarkEdits);
                await transaction.CommitAsync();

                return (true, "PD Plan saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private async Task<TrnBudgetMonthModel> GetOrCreateBudgetMonthAsync(
            int itemId,
            int rowR,
            int year,
            int month,
            string modifierName,
            DateTime now,
            Dictionary<(int ItemId, int RowR), TrnBudgetMonthModel> cache)
        {
            var key = (itemId, rowR);
            if (cache.TryGetValue(key, out var cached)) return cached;

            var monthRow = await _s1context.TrnBudgetMonth
                .FirstOrDefaultAsync(m => m.budget_item_id == itemId
                                        && m.budget_item_row_r == rowR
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
                    budget_item_row_r = rowR,
                    budget_month_isactive = true,
                    budget_month_isfrozen = false,
                    created_by = modifierName,
                    created_date = now
                };
                _s1context.TrnBudgetMonth.Add(monthRow);
                await _s1context.SaveChangesAsync();
            }

            cache[key] = monthRow;
            return monthRow;
        }

        private async Task<TrnBudgetWeekModel> GetOrCreateBudgetWeekAsync(
            TrnBudgetMonthModel monthRow, int weekNo, string modifierName, DateTime now)
        {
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
                await _s1context.SaveChangesAsync();
            }

            return weekRow;
        }

        private async Task UpsertCurrentWeekVersionAsync(
            int weekId,
            decimal? value,
            bool hasRemarkEdit,
            string? remark,
            string modifierName,
            DateTime now)
        {
            var versions = await _s1context.TrnBudgetWeekVersion
                .Where(v => v.budget_week_id == weekId)
                .OrderByDescending(v => v.budget_week_version_no)
                .ThenByDescending(v => v.budget_week_version_id)
                .ToListAsync();

            var current = versions.FirstOrDefault(v => v.budget_week_version_iscurrent);
            var nextRemark = hasRemarkEdit ? remark : current?.budget_week_version_remark;
            if (current != null && current.budget_week_version_plan == value &&
                current.budget_week_version_remark == nextRemark)
                return;

            if (current != null)
            {
                current.budget_week_version_iscurrent = false;
                current.modified_by = modifierName;
                current.modified_date = now;
            }

            _s1context.TrnBudgetWeekVersion.Add(new TrnBudgetWeekVersionModel
            {
                budget_week_id = weekId,
                budget_week_version_no = versions.Count == 0 ? 1 : versions.Max(v => v.budget_week_version_no) + 1,
                budget_week_version_type = versions.Count == 0 ? "Initial" : "Revision",
                budget_week_version_plan = value,
                budget_week_version_remark = nextRemark,
                budget_week_version_iscurrent = true,
                created_by = modifierName,
                created_date = now
            });
        }

        // ── Sync helper: roll up each week's current version → the month's current version ──
        private async Task SyncBudgetMonthVersionFromWeeksAsync(
            List<int> monthIds,
            string modifierName,
            DateTime now,
            Dictionary<int, string?>? monthRemarkEdits = null)
        {
            if (monthIds.Count == 0) return;

            var weeks = await _s1context.TrnBudgetWeek
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            var weekIds = weeks.Select(w => w.budget_week_id).ToList();

            var currentWeekVersions = await _s1context.TrnBudgetWeekVersion
                .Where(v => weekIds.Contains(v.budget_week_id) && v.budget_week_version_iscurrent)
                .ToListAsync();

            var monthVersions = await _s1context.TrnBudgetMonthVersion
                .Where(v => monthIds.Contains(v.budget_month_id))
                .ToListAsync();

            foreach (var monthId in monthIds)
            {
                var sum = weeks.Where(w => w.budget_month_id == monthId)
                    .Sum(w => currentWeekVersions.FirstOrDefault(v => v.budget_week_id == w.budget_week_id)?.budget_week_version_plan ?? 0);

                var versions = monthVersions
                    .Where(v => v.budget_month_id == monthId)
                    .ToList();
                var current = versions.FirstOrDefault(v => v.budget_month_version_iscurrent);
                string? requestedRemark = null;
                var hasRemarkEdit = monthRemarkEdits != null &&
                                    monthRemarkEdits.TryGetValue(monthId, out requestedRemark);
                var nextRemark = hasRemarkEdit ? requestedRemark : current?.budget_month_version_remark;

                if (current != null && current.budget_month_version_plan == sum &&
                    current.budget_month_version_remark == nextRemark)
                    continue;

                if (current != null)
                {
                    current.budget_month_version_iscurrent = false;
                    current.modified_by = modifierName;
                    current.modified_date = now;
                }

                _s1context.TrnBudgetMonthVersion.Add(new TrnBudgetMonthVersionModel
                {
                    budget_month_id = monthId,
                    budget_month_version_no = versions.Count == 0 ? 1 : versions.Max(v => v.budget_month_version_no) + 1,
                    budget_month_version_type = versions.Count == 0 ? "Initial" : "Revision",
                    budget_month_version_plan = sum,
                    budget_month_version_remark = nextRemark,
                    budget_month_version_iscurrent = true,
                    created_by = modifierName,
                    created_date = now
                });
            }

            await _s1context.SaveChangesAsync();
        }

        private async Task SyncBudgetMonthActualFromWeeksAsync(
            List<int> monthIds,
            string modifierName,
            DateTime now)
        {
            if (monthIds.Count == 0) return;

            var months = await _s1context.TrnBudgetMonth
                .Where(m => monthIds.Contains(m.budget_month_id) && m.budget_month_isactive)
                .ToListAsync();
            var weeks = await _s1context.TrnBudgetWeek
                .Where(w => monthIds.Contains(w.budget_month_id) && w.budget_week_isactive)
                .ToListAsync();

            foreach (var month in months)
            {
                month.budget_month_actual = weeks
                    .Where(w => w.budget_month_id == month.budget_month_id)
                    .Sum(w => w.budget_week_actual_override ?? w.budget_week_actual ?? 0m);
                month.modified_by = modifierName;
                month.modified_date = now;
            }

            await _s1context.SaveChangesAsync();
        }

        // Mirrors the client's util.isPct()/util.isPrice() (PDPlan.cshtml) so a Price/Cost or
        // %-unit row can never be saved as a Plan figure server-side either.
        private static bool IsPctUnit(string unit) => unit == "%NG" || unit.Contains('%');
        private static bool IsPriceUnit(string unit) => unit.StartsWith("Price", StringComparison.Ordinal) || unit.StartsWith("Cost", StringComparison.Ordinal);

    }
}
