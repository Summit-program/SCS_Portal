using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public class ApproverOption
    {
        public string Email { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public class VisitorRequestCreateVM
    {
        public List<string> DeptCodes { get; set; } = new();   // from PNM_Dept, digits stripped (11TL01 -> TL)
        public List<string> Requesters { get; set; } = new();  // all active employee names (requester picker)
        public List<ApproverOption> Approvers { get; set; } = new();
        public string CurrentUserName { get; set; } = string.Empty;   // logged-in employee — requester default
        public VisitorRequestEditData? Edit { get; set; }             // set only when editing an existing request
    }

    public partial class VisitorRequestService
    {
        // "11TL01" -> "TL" : drop digits, keep letters, upper-cased. Shared with BaseController via DeptCodeHelper.
        internal static string StripDeptCode(string? code) => Helpers.DeptCodeHelper.Strip(code);

        public VisitorRequestCreateVM GetCreatePageData(string employeeCode)
        {
            var vm = new VisitorRequestCreateVM();

            // Requester default = the logged-in employee's full name.
            vm.CurrentUserName = _tigercontext.PNT_Person.AsNoTracking()
                .Where(p => p.PersonCode == employeeCode && p.ResignStatus == true && p.ChkDeletePerson == true)
                .Select(p => ((p.FnameE ?? "") + " " + (p.LnameE ?? "")).Trim())
                .FirstOrDefault() ?? string.Empty;

            // Department dropdown: distinct stripped codes from Tiger PNM_Dept.
            vm.DeptCodes = _tigercontext.PNM_Dept.AsNoTracking()
                .Where(d => d.deptCode != null)
                .Select(d => d.deptCode!)
                .ToList()
                .Select(StripDeptCode)
                .Where(c => c.Length > 0)
                .Distinct()
                .OrderBy(c => c)
                .ToList();

            // Requester dropdown: all active employees, by full name.
            vm.Requesters = _tigercontext.PNT_Person.AsNoTracking()
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true)
                .Select(p => (p.FnameE ?? "") + " " + (p.LnameE ?? ""))
                .ToList()
                .Select(n => n.Trim())
                .Where(n => n.Length > 0)
                .Distinct()
                .OrderBy(n => n)
                .ToList();

            // Approver dropdown: people who hold Visitor.approver as a *real* approver.
            //   Role grants count — EXCEPT the Admin role (a plain admin isn't an approver).
            //   An admin who IS an approver gets a person-level grant, so they still appear via personGrants below.
            var roleIdsWithPerm = _s1context.MasRolePermission.AsNoTracking()
                .Where(rp => rp.permission_code == ApproverPermCode && rp.is_allowed && rp.role_id != AppConstants.RoleIds.Admin)
                .Select(rp => rp.role_id)
                .ToList();

            var personGrants = _s1context.MasPersonPermission.AsNoTracking()
                .Where(pp => pp.permission_code == ApproverPermCode && pp.is_allowed)
                .Select(pp => pp.personID)
                .ToList();

            var personDenies = _s1context.MasPersonPermission.AsNoTracking()
                .Where(pp => pp.permission_code == ApproverPermCode && !pp.is_allowed)
                .Select(pp => pp.personID)
                .ToList();

            var approverRows = _s1context.MasAuthorize.AsNoTracking()
                .Where(a => a.is_active == true
                         && a.email != null
                         && ((a.role_id != null && roleIdsWithPerm.Contains(a.role_id.Value)) || personGrants.Contains(a.personID))
                         && !personDenies.Contains(a.personID))
                .Select(a => new { a.personID, a.email })
                .ToList();

            if (approverRows.Count > 0)
            {
                var ids = approverRows.Select(a => a.personID).ToList();
                var nameMap = _tigercontext.PNT_Person.AsNoTracking()
                    .Where(p => ids.Contains(p.PersonID))
                    .Select(p => new { p.PersonID, Name = p.FnameE + " " + p.LnameE })
                    .ToDictionary(p => p.PersonID, p => p.Name);

                vm.Approvers = approverRows
                    .Select(a => new ApproverOption
                    {
                        Email = a.email!,
                        Name = nameMap.TryGetValue(a.personID, out var n) ? n : a.email!
                    })
                    .OrderBy(a => a.Name)
                    .ToList();
            }

            return vm;
        }
    }
}
