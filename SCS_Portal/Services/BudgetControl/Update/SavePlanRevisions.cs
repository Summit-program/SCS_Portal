using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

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

        public async Task<(bool success, string message)> SavePlanRevisionAsync(
            OtPlanRevisionSaveRequest request, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                // 1. Ensure TrnOTMonth exists for each dept code in request.Rows
                var dbMonths = new Dictionary<string, TrnOTMonthModel>();
                foreach (var r in request.Rows)
                {
                    var otMonth = await _s1context.TrnOTMonth
                        .FirstOrDefaultAsync(m => m.ot_month_budget_year == request.Year
                                               && m.ot_month_budget_month == request.Month
                                               && m.dept_cmb2code == r.DeptCode
                                               && m.ot_month_isactive == true);

                    if (otMonth == null)
                    {
                        otMonth = new TrnOTMonthModel
                        {
                            ot_month_budget_year = request.Year,
                            ot_month_budget_month = request.Month,
                            dept_cmb2code = r.DeptCode,
                            ot_month_isactive = true,
                            created_by = modifierName,
                            created_date = DateTimeHelper.NowUnspecified
                        };
                        _s1context.TrnOTMonth.Add(otMonth);
                        await _s1context.SaveChangesAsync(); // save to get ID
                    }
                    dbMonths[r.DeptCode] = otMonth;
                }

                // 2. Save/Update based on type
                if (request.Type == "initial")
                {
                    // Update the TrnOTMonth values directly
                    foreach (var r in request.Rows)
                    {
                        if (dbMonths.TryGetValue(r.DeptCode, out var otMonth))
                        {
                            otMonth.ot_month_plan_man = r.PlanMan;
                            otMonth.ot_month_plan_manplan = r.PlanOtMan;
                            otMonth.ot_month_plan_hours = r.PlanHours;
                            otMonth.ot_month_plan_amount = r.PlanAmount;
                            otMonth.modified_by = modifierName;
                            otMonth.modified_date = DateTimeHelper.NowUnspecified;
                        }
                    }
                }
                else // type == "revise"
                {
                    // Calculate next version number
                    var monthIds = dbMonths.Values.Select(m => m.ot_month_id).ToList();
                    var existingVersions = await _s1context.TrnOTMonthVersion
                        .Where(v => monthIds.Contains(v.ot_month_id) && v.ot_month_version_isactive == true)
                        .ToListAsync();
                    int targetVersionNo = (existingVersions.Any() ? existingVersions.Max(v => v.ot_month_version_no ?? 0) : 0) + 1;

                    foreach (var r in request.Rows)
                    {
                        if (dbMonths.TryGetValue(r.DeptCode, out var otMonth))
                        {
                            // Deactivate other version currents
                            var otherVersions = await _s1context.TrnOTMonthVersion
                                .Where(v => v.ot_month_id == otMonth.ot_month_id
                                         && v.ot_month_version_isactive == true)
                                .ToListAsync();

                            foreach (var ov in otherVersions)
                            {
                                ov.ot_month_version_iscurrent = false;
                                ov.modified_by = modifierName;
                                ov.modified_date = DateTimeHelper.NowUnspecified;
                            }

                            // Create a new version record
                            var ver = new TrnOTMonthVersionModel
                            {
                                ot_month_id = otMonth.ot_month_id,
                                ot_month_version_no = targetVersionNo,
                                ot_month_version_type = "Revision",
                                ot_month_version_isactive = true,
                                ot_month_version_plan_man = r.PlanMan,
                                ot_month_version_plan_manplan = r.PlanOtMan,
                                ot_month_version_plan_hours = r.PlanHours,
                                ot_month_version_plan_amount = r.PlanAmount,
                                ot_month_version_remark = $"Rev.{targetVersionNo}",
                                ot_month_version_iscurrent = true,
                                created_by = modifierName,
                                created_date = DateTimeHelper.NowUnspecified
                            };
                            _s1context.TrnOTMonthVersion.Add(ver);
                        }
                    }
                }

                await _s1context.SaveChangesAsync();
                return (true, "Plan saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
