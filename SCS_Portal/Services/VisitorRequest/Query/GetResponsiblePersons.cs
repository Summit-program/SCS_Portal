using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // Active employees whose department (PNM_Dept code, digits stripped) matches the chosen dept code.
        public List<string> GetResponsiblePersonsByDept(string deptCode)
        {
            deptCode = StripDeptCode(deptCode);
            if (deptCode.Length == 0) return new();

            // Resolve which Tiger deptIDs map to this stripped code.
            var deptIds = _tigercontext.PNM_Dept.AsNoTracking()
                .Where(d => d.deptCode != null)
                .Select(d => new { d.deptID, d.deptCode })
                .ToList()
                .Where(d => StripDeptCode(d.deptCode) == deptCode)
                .Select(d => d.deptID)
                .ToList();
            if (deptIds.Count == 0) return new();

            return _tigercontext.PNT_Person.AsNoTracking()
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true && deptIds.Contains(p.deptID))
                .Select(p => (p.FnameE ?? "") + " " + (p.LnameE ?? ""))
                .ToList()
                .Select(n => n.Trim())
                .Where(n => n.Length > 0)
                .Distinct()
                .OrderBy(n => n)
                .ToList();
        }
    }
}
