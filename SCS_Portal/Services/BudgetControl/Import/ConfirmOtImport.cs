using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Writes an approved <see cref="OtImportPreview"/> into the period it was parsed for,
        /// overwriting Plan and Actual for every department it covers. Comments
        /// (ot_month_remark / ot_week_remark) are deliberately left alone — the workbook has no
        /// column for them, so an import must never wipe what HR typed.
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
                //    month/week rows are created exactly the same way.
                var planRows = new List<OtWeekPlanSaveRow>();
                foreach (var r in preview.Rows)
                {
                    for (int i = 0; i < 4; i++)
                    {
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

                // 3. Weekly Actual — the week rows exist by now, so write them directly rather
                //    than going through SaveOtWeekActualAsync (which is keyed by ot_week_id).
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
                foreach (var r in preview.HasMonthlyBlock ? preview.Rows : Enumerable.Empty<OtImportRow>())
                {
                    if (!monthByDept.TryGetValue(r.DeptCode, out var otMonth)) continue;

                    otMonth.ot_month_plan_man      = r.MonthPlanMan;
                    otMonth.ot_month_plan_manplan  = r.MonthPlanOtMan;
                    otMonth.ot_month_plan_hours    = r.MonthPlanHours;
                    otMonth.ot_month_plan_amount   = r.MonthPlanAmount;
                    otMonth.ot_month_actual_man    = r.MonthActualMan;
                    otMonth.ot_month_actual_hours  = r.MonthActualHours;
                    otMonth.ot_month_actual_amount = r.MonthActualAmount;
                    otMonth.ot_month_avg_man       = r.MonthActualAvgMan;
                    otMonth.modified_by            = modifierName;
                    otMonth.modified_date          = now;
                }

                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();

                return (true, $"Imported {preview.Rows.Count} departments for {preview.MonthLabel} {preview.Year}.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
