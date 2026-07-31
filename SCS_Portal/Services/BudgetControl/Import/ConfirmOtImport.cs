using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Writes an approved <see cref="OtImportPreview"/> into the period it was parsed for,
        /// overwriting Plan for every department it covers. Actual and the monthly comment are
        /// only written where the sheet actually carried something: blanks read as 0 / empty
        /// string, and stamping those would wipe what HR and Accounting keyed into the dashboard.
        /// Weekly comments (ot_week_remark) have no column in the workbook and are never touched.
        ///
        /// Order matters: the weeks are saved through SaveOtWeekPlanAsync, which re-derives the
        /// month totals from those weeks; the sheet's own monthly figures are therefore stamped
        /// on afterwards, since the workbook — not the roll-up — is the authority here.
        /// </summary>
        public async Task<(bool success, string message)> ConfirmOtImportAsync(
            OtImportPreview preview, string employeeId)
        {
            if (preview == null || preview.Rows.Count == 0)
                return (false, "Nothing to import.");
            if (preview.Month < 1 || preview.Month > 12)
                return (false, "Invalid month.");

            // Re-check rather than trust the preview: the period may have been frozen in between.
            var isFrozen = await _s1context.TrnOTMonth
                .AnyAsync(m => m.ot_month_budget_year  == preview.Year
                            && m.ot_month_budget_month == preview.Month
                            && m.ot_month_isactive     == true
                            && m.ot_month_isfrozen     == true);
            if (isFrozen)
                return (false, "This period is frozen. UnFreeze it before importing.");

            var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
            var now = DateTimeHelper.NowUnspecified;
            var deptCodes = preview.Rows.Select(r => r.DeptCode).ToList();

            // Re-derived from the rows, not read off the preview — the payload came back from the
            // browser, and this decides whether Actual gets overwritten.
            var actualScope = ResolveOtImportActualScope(preview.Rows);
            var planScope   = ResolveOtImportPlanScope(preview.Rows);

            using var tx = await _s1context.Database.BeginTransactionAsync();
            try
            {
                // 1. Week date ranges — only those the sheet stated for this exact period.
                //    SaveOtWeekConfigAsync auto-creates the placeholder month/week rows that
                //    hold the dates, so the weekly writes below always find a row.
                var datedWeeks = preview.Weeks.Where(w => w.StartDate.HasValue && w.EndDate.HasValue).ToList();
                if (datedWeeks.Count > 0)
                {
                    var (cfgOk, cfgMsg) = await SaveOtWeekConfigAsync(new OtWeekConfigSaveRequest
                    {
                        Year      = preview.Year,
                        Month     = preview.Month,
                        DeptCodes = deptCodes,
                        Weeks     = datedWeeks.Select(w => new OtWeekConfigSaveRow
                        {
                            Year      = preview.Year,
                            Month     = preview.Month,
                            WeekNo    = w.WeekNo,
                            StartDate = w.StartDate,
                            EndDate   = w.EndDate
                        }).ToList()
                    }, employeeId);

                    if (!cfgOk)
                    {
                        await tx.RollbackAsync();
                        return (false, $"Could not set the week dates: {cfgMsg}");
                    }
                }

                // 2. Weekly Plan — reuses the same path HR's inline editing takes, so the
                //    month/week rows are created exactly the same way. Only the weeks the sheet
                //    actually carried figures for: a period the workbook has not laid out yet has
                //    no weekly block, every figure parses as 0, and writing those would zero the
                //    weekly Plan HR keyed into the dashboard.
                var planRows = new List<OtWeekPlanSaveRow>();
                foreach (var r in preview.Rows)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        if (!planScope.Week[i]) continue;

                        planRows.Add(new OtWeekPlanSaveRow
                        {
                            Year       = preview.Year,
                            Month      = preview.Month,
                            DeptCode   = r.DeptCode,
                            WeekNo     = i + 1,
                            PlanMan    = r.WeekPlanMan[i],
                            PlanOtMan  = r.WeekPlanOtMan[i],
                            PlanHours  = r.WeekPlanHours[i],
                            PlanAmount = r.WeekPlanAmount[i]
                        });
                    }
                }

                var (planOk, planMsg) = await SaveOtWeekPlanAsync(planRows, employeeId);
                if (!planOk)
                {
                    await tx.RollbackAsync();
                    return (false, $"Could not save the weekly plan: {planMsg}");
                }

                // A sheet with no weekly Plan and no dated weeks has created nothing so far, yet
                // the monthly figures below still need a month row per department to land on.
                await EnsureOtMonthsAsync(preview.Year, preview.Month, deptCodes, modifierName, now);

                // 3. Weekly Actual — the week rows exist by now, so write them directly rather
                //    than going through SaveOtWeekActualAsync (which is keyed by ot_week_id).
                //    Only the weeks the sheet actually carried figures for: the workbook leaves
                //    Actual blank until the month closes, and blank parses as 0, so writing them
                //    unconditionally would wipe what HR keyed in the dashboard.
                var months = await _s1context.TrnOTMonth
                    .Where(m => m.ot_month_budget_year  == preview.Year
                             && m.ot_month_budget_month == preview.Month
                             && m.ot_month_isactive     == true
                             && deptCodes.Contains(m.dept_cmb2code))
                    .ToListAsync();
                var monthByDept = months.ToDictionary(m => m.dept_cmb2code);

                var monthIds = months.Select(m => m.ot_month_id).ToList();
                var weeks = await _s1context.TrnOTWeek
                    .Where(w => monthIds.Contains(w.ot_month_id) && w.ot_week_isactive == true)
                    .ToListAsync();

                foreach (var r in preview.Rows)
                {
                    if (!monthByDept.TryGetValue(r.DeptCode, out var otMonth)) continue;

                    for (int i = 0; i < 4; i++)
                    {
                        if (!actualScope.Week[i]) continue;

                        var week = weeks.FirstOrDefault(w => w.ot_month_id == otMonth.ot_month_id
                                                          && w.ot_week_no  == i + 1);
                        if (week == null) continue;

                        week.ot_week_actual_man    = r.WeekActualMan[i];
                        week.ot_week_actual_hours  = r.WeekActualHours[i];
                        week.ot_week_actual_amount = r.WeekActualAmount[i];
                        week.modified_by           = modifierName;
                        week.modified_date         = now;
                    }
                }

                await _s1context.SaveChangesAsync();

                // 4. Monthly figures straight from the sheet — last, so they survive the
                //    roll-up SaveOtWeekPlanAsync performed in step 2. Skipped entirely when the
                //    sheet had no monthly block, so the roll-up stands rather than being zeroed.
                //    Actual Man and Actual Hrs/Baht are gated separately: the sheet types Man in
                //    by hand but derives Hrs/Baht from the weekly Actual columns, so one can carry
                //    figures while the other is still all zero.
                foreach (var r in preview.HasMonthlyBlock ? preview.Rows : Enumerable.Empty<OtImportRow>())
                {
                    if (!monthByDept.TryGetValue(r.DeptCode, out var otMonth)) continue;

                    otMonth.ot_month_plan_man      = r.MonthPlanMan;
                    otMonth.ot_month_plan_manplan  = r.MonthPlanOtMan;
                    otMonth.ot_month_plan_hours    = r.MonthPlanHours;
                    otMonth.ot_month_plan_amount   = r.MonthPlanAmount;

                    if (actualScope.MonthMan)
                    {
                        otMonth.ot_month_actual_man = r.MonthActualMan;
                        otMonth.ot_month_avg_man    = r.MonthActualAvgMan;
                    }

                    if (actualScope.MonthAmount)
                    {
                        otMonth.ot_month_actual_hours  = r.MonthActualHours;
                        otMonth.ot_month_actual_amount = r.MonthActualAmount;
                    }

                    otMonth.modified_by   = modifierName;
                    otMonth.modified_date = now;
                }

                // 5. "Comment Actual <MON>" — its own pass, because the column sits outside the
                //    monthly block and must still land when that block is missing. A blank cell
                //    never overwrites: HR and Accounting type comments straight into the
                //    dashboard, and an import that carries none has nothing to replace them with.
                var commentCount = 0;
                foreach (var r in preview.Rows)
                {
                    var comment = TrimOtRemark(r.Comment);
                    if (comment == null) continue;
                    if (!monthByDept.TryGetValue(r.DeptCode, out var otMonth)) continue;

                    otMonth.ot_month_remark = comment;
                    otMonth.modified_by     = modifierName;
                    otMonth.modified_date   = now;
                    commentCount++;
                }

                // 6. "Comment <MON> vs <PREV> revised" — the second comment column, same pass and
                //    same blank-never-overwrites rule as the one above.
                var compareCommentCount = 0;
                foreach (var r in preview.Rows)
                {
                    var comment = TrimOtRemark(r.CommentCompare);
                    if (comment == null) continue;
                    if (!monthByDept.TryGetValue(r.DeptCode, out var otMonth)) continue;

                    otMonth.ot_month_remark_compare = comment;
                    otMonth.modified_by             = modifierName;
                    otMonth.modified_date           = now;
                    compareCommentCount++;
                }

                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();

                var msg = $"Imported {preview.Rows.Count} departments for {preview.MonthLabel} {preview.Year}.";
                msg += commentCount > 0
                    ? $" {commentCount} comment(s) applied."
                    : " No comments in the sheet, so existing comments were left untouched.";
                msg += compareCommentCount > 0
                    ? $" {compareCommentCount} \"vs revised\" comment(s) applied."
                    : " No \"vs revised\" comments in the sheet, so those were left untouched.";
                if (!planScope.AnyWeek)
                    msg += " The sheet carried no weekly Plan, so the weekly Plan was left untouched.";
                else if (planScope.Week.Any(w => !w))
                    msg += " Some weeks had no Plan in the sheet and were left untouched.";
                if (actualScope.None)
                    msg += " The sheet carried no Actual figures, so Actual was left untouched.";
                else if (!actualScope.AnyWeek || !actualScope.MonthAmount || !actualScope.MonthMan)
                    msg += " Some Actual columns were empty in the sheet and were left untouched.";

                return (true, msg);
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        /// Creates the TrnOTMonth rows the import is about to write to, for any department that
        /// doesn't have one for the period yet. Normally SaveOtWeekConfigAsync or
        /// SaveOtWeekPlanAsync has already done this; neither runs when the sheet carried no
        /// dated weeks and no weekly Plan, which is exactly when the monthly block is all there is.
        private async Task EnsureOtMonthsAsync(int year, int month, List<string> deptCodes,
                                               string modifierName, DateTime now)
        {
            var existing = await _s1context.TrnOTMonth
                .Where(m => m.ot_month_budget_year  == year
                         && m.ot_month_budget_month == month
                         && m.ot_month_isactive     == true)
                .Select(m => m.dept_cmb2code)
                .ToListAsync();
            var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);

            var missing = deptCodes.Where(d => !existingSet.Contains(d)).Distinct().ToList();
            if (missing.Count == 0) return;

            foreach (var dept in missing)
            {
                _s1context.TrnOTMonth.Add(new TrnOTMonthModel
                {
                    ot_month_budget_year  = year,
                    ot_month_budget_month = month,
                    dept_cmb2code         = dept,
                    ot_month_isactive     = true,
                    created_by            = modifierName,
                    created_date          = now
                });
            }

            await _s1context.SaveChangesAsync();
        }
    }
}
