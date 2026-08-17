using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.DeptScope
{
    public partial class BudgetScopeService
    {
        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะต้องการ deptCode/deptName ของคนคนเดียว
        // (join PNT_Person กับ PNM_Dept ตาม PersonCode) ซึ่ง IEmployeeLookupService
        // ยังไม่รองรับ — เป็น known deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน
        public async Task<(string? DeptCode, string? DeptName, string? DeptNameE)> GetPersonDeptCodeAsync(string employeeId)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employeeId && p.ResignStatus == true && p.ChkDeletePerson == true)
                .Join(_tigercontext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new { dept.deptCode, dept.deptName, dept.deptNameE })
                .FirstOrDefaultAsync();

            if (person == null)
            {
                return (null, null, null);
            }

            var consolidation = DeptConsolidations
                .FirstOrDefault(c => !string.IsNullOrEmpty(person.deptCode) && person.deptCode.EndsWith(c.SourceSuffix));

            if (consolidation.TargetSuffix != null)
            {
                // OrderBy is what makes this answer stable. A dept code is a 2-digit running
                // number plus a 2-character department ("20CT", "19TP"), so the prefix carries
                // nothing that could narrow the match — the suffix is all there is to go on.
                // Today exactly one row ends in each suffix, but without an explicit order SQL
                // Server is free to return a different one per call the moment a second appears,
                // which would move an employee between departments with nothing to show for it.
                var targetDept = await _tigercontext.PNM_Dept
                    .Where(d => d.deptCode != null && d.deptCode.EndsWith(consolidation.TargetSuffix))
                    .OrderBy(d => d.deptCode)
                    .FirstOrDefaultAsync();

                if (targetDept != null)
                {
                    return (targetDept.deptCode, targetDept.deptName, targetDept.deptNameE);
                }
            }

            return (person.deptCode, person.deptName, person.deptNameE);
        }

        // Some departments' Budget/GL is consolidated into another (no separate MasMapGlDept
        // mappings exist under the source dept) — employees are treated as the target dept
        // everywhere in Budget Control. CT→TP: Cutting into Tapping. TL→EN, QC→QA: same pattern.
        private static readonly (string SourceSuffix, string TargetSuffix)[] DeptConsolidations =
        {
            ("CT", "TP"),
            ("TL", "EN"),
            ("QC", "QA"),
        };
    }
}
