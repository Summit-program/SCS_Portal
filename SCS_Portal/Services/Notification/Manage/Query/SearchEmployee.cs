using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public partial class NotificationAdminService
    {
        public List<EmployeeSearchResultVM> SearchEmployee(string q)
        {
            q = (q ?? "").Trim();
            if (q.Length == 0) return new();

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
