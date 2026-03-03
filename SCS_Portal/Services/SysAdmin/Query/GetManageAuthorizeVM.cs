using SCS_Portal.Models.Shared;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public ManageAuthorizeVM GetManageAuthorizeVM()
        {
            var authorizeList = _s1context.MasAuthorize
                .Include(a => a.Role)
                .ToList();

            var personIds = authorizeList.Select(a => a.personID).ToList();
            var persons = _tigercontext.PNT_Person
                .Where(p => personIds.Contains(p.PersonID))
                .ToDictionary(p => p.PersonID);

            var rows = authorizeList.Select(a =>
            {
                persons.TryGetValue(a.personID, out var person);
                return new AuthorizeRowVM
                {
                    PersonID = a.personID,
                    PersonCode = person?.PersonCode ?? a.personID.ToString(),
                    EmployeeName = ((person?.FnameE ?? "") + " " + (person?.LnameE ?? "")).Trim(),
                    RoleId = a.role_id,
                    RoleName = a.Role?.role_name,
                    Email = a.email,
                    EmailGroup = a.email_group,
                    IsActive = a.is_active ?? false
                };
            }).OrderBy(r => r.RoleId).ThenBy(r => r.EmployeeName).ToList();

            return new ManageAuthorizeVM
            {
                Rows = rows,
                Roles = _s1context.MasRole.Where(r => r.role_isactive).OrderBy(r => r.role_id).ToList()
            };
        }
    }
}
