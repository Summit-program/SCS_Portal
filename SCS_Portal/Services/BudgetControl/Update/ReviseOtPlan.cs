using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> ReviseOtPlanAsync(
            OtReviseRequest request, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                // 1. Mark existing month versions as not current ───────────────
                var existingMonthVersions = await _s1context.TrnOTMonthVersion
                    .Where(v => v.ot_month_id == request.OtMonthId
                             && v.ot_month_version_iscurrent == true
                             && v.ot_month_version_isactive  == true)
                    .ToListAsync();

                int nextVersionNo = (existingMonthVersions.Any()
                    ? existingMonthVersions.Max(v => v.ot_month_version_no ?? 0)
                    : 0) + 1;

                foreach (var v in existingMonthVersions)
                {
                    v.ot_month_version_iscurrent = false;
                    v.modified_by  = modifierName;
                    v.modified_date = DateTimeHelper.NowUnspecified;
                }

                // 2. Insert new month version ──────────────────────────────────
                var newMonthVersion = new TrnOTMonthVersionModel
                {
                    ot_month_id                  = request.OtMonthId,
                    ot_month_version_no           = nextVersionNo,
                    ot_month_version_type         = nextVersionNo == 1 ? "Initial" : "Revision",
                    ot_month_version_plan_man     = request.RevPlanMan,
                    ot_month_version_plan_manplan = request.RevPlanOtMan,
                    ot_month_version_plan_hours   = request.RevPlanHours,
                    ot_month_version_plan_amount  = request.RevPlanAmount,
                    ot_month_version_remark       = request.RevRemark,
                    ot_month_version_iscurrent    = true,
                    ot_month_version_isactive     = true,
                    created_by                    = modifierName,
                    created_date                  = DateTimeHelper.NowUnspecified
                };
                _s1context.TrnOTMonthVersion.Add(newMonthVersion);
                await _s1context.SaveChangesAsync();

                // 3. Handle week revisions ─────────────────────────────────────
                foreach (var wr in request.WeekRevisions)
                {
                    // Mark existing week versions as not current
                    var existingWeekVersions = await _s1context.TrnOTWeekVersion
                        .Where(v => v.ot_week_id == wr.OtWeekId
                                 && v.ot_week_version_iscurrent == true
                                 && v.ot_week_version_isactive  == true)
                        .ToListAsync();

                    int nextWeekVersionNo = (existingWeekVersions.Any()
                        ? existingWeekVersions.Max(v => v.ot_week_version_no ?? 0)
                        : 0) + 1;

                    foreach (var v in existingWeekVersions)
                    {
                        v.ot_week_version_iscurrent = false;
                        v.modified_by  = modifierName;
                        v.modified_date = DateTimeHelper.NowUnspecified;
                    }

                    _s1context.TrnOTWeekVersion.Add(new TrnOTWeekVersionModel
                    {
                        ot_week_id                   = wr.OtWeekId,
                        ot_month_version_id          = newMonthVersion.ot_month_version_id,
                        ot_week_version_no           = nextWeekVersionNo,
                        ot_week_version_type         = nextWeekVersionNo == 1 ? "Initial" : "Revision",
                        ot_week_version_plan_man     = wr.RevPlanMan,
                        ot_week_version_plan_manplan = wr.RevPlanOtMan,
                        ot_week_version_plan_hours   = wr.RevPlanHours,
                        ot_week_version_plan_amount  = wr.RevPlanAmount,
                        ot_week_version_remark       = wr.RevRemark,
                        ot_week_version_iscurrent    = true,
                        ot_week_version_isactive     = true,
                        created_by                   = modifierName,
                        created_date                 = DateTimeHelper.NowUnspecified
                    });
                }

                await _s1context.SaveChangesAsync();
                return (true, "Revision saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
