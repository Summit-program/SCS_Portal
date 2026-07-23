using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public List<EmployeeSearchResultVM> SearchEmployee(string q)
        {
            return _tigercontext.PNT_Person
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true &&
                    (p.PersonCode!.Contains(q) ||
                     (p.FnameE + " " + p.LnameE).Contains(q)))
                .OrderBy(p => p.PersonCode)
                .Take(10)
                .Select(p => new EmployeeSearchResultVM
                {
                    personID = p.PersonID,
                    personCode = p.PersonCode,
                    name = p.FnameE + " " + p.LnameE
                })
                .ToList();
        }
    }
}
