using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<OtPlanRevisionResponseDto> GetPlanRevisionsAsync(int year, int month)
        {
            var res = new OtPlanRevisionResponseDto();

            // 1. Get all active months for the specified year/month
            var months = await _s1context.TrnOTMonth
                .AsNoTracking()
                .Where(m => m.ot_month_budget_year == year
                         && m.ot_month_budget_month == month
                         && m.ot_month_isactive == true)
                .ToListAsync();

            if (!months.Any())
            {
                res.HasInitial = false;
                res.HasRevision = false;
                return res;
            }

            res.HasInitial = true;
            res.InitialRows = months.Select(m => new OtPlanRevisionRowDto
            {
                DeptCode = m.dept_cmb2code,
                PlanMan = m.ot_month_plan_man ?? 0,
                PlanOtMan = m.ot_month_plan_manplan ?? 0,
                PlanHours = m.ot_month_plan_hours ?? 0,
                PlanAmount = m.ot_month_plan_amount ?? 0
            }).ToList();

            var monthIds = months.Select(m => m.ot_month_id).ToList();

            // 2. Fetch current version from TrnOTMonthVersion (where ot_month_version_iscurrent == true)
            var currentVersions = await _s1context.TrnOTMonthVersion
                .AsNoTracking()
                .Where(v => monthIds.Contains(v.ot_month_id)
                         && v.ot_month_version_iscurrent == true
                         && v.ot_month_version_isactive == true)
                .ToListAsync();

            if (currentVersions.Any())
            {
                res.HasRevision = true;
                res.ReviseRows = currentVersions.Select(v =>
                {
                    var m = months.FirstOrDefault(x => x.ot_month_id == v.ot_month_id);
                    return new OtPlanRevisionRowDto
                    {
                        DeptCode = m?.dept_cmb2code ?? string.Empty,
                        PlanMan = v.ot_month_version_plan_man ?? 0,
                        PlanOtMan = v.ot_month_version_plan_manplan ?? 0,
                        PlanHours = v.ot_month_version_plan_hours ?? 0,
                        PlanAmount = v.ot_month_version_plan_amount ?? 0
                    };
                }).ToList();
            }
            else
            {
                res.HasRevision = false;
                // If no revision exists, reviseRows should match initialRows (as a fallback/starting point)
                res.ReviseRows = months.Select(m => new OtPlanRevisionRowDto
                {
                    DeptCode = m.dept_cmb2code,
                    PlanMan = m.ot_month_plan_man ?? 0,
                    PlanOtMan = m.ot_month_plan_manplan ?? 0,
                    PlanHours = m.ot_month_plan_hours ?? 0,
                    PlanAmount = m.ot_month_plan_amount ?? 0
                }).ToList();
            }

            return res;
        }
    }
}
