using SCS_Portal.Models.Permission;
using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SaveAuthorizeAsync(string personCode, int roleId, string? email, string? emailGroup, bool isActive, string empId)
        {
            var person = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);
            if (person == null) return (false, "Employee not found or inactive.");

            var name = await GetEmployeeNameAsync(empId);

            var existing = await _s1context.MasAuthorize.FindAsync(person.PersonID);
            if (existing != null)
            {
                existing.role_id = roleId;
                existing.email = string.IsNullOrWhiteSpace(email) ? null : email;
                existing.email_group = string.IsNullOrWhiteSpace(emailGroup) ? null : emailGroup;
                existing.is_active = isActive;
                existing.modified_by = name;
                existing.modified_date = DateTimeHelper.NowUnspecified;
            }
            else
            {
                _s1context.MasAuthorize.Add(new MasAuthorizeModel
                {
                    personID = person.PersonID,
                    role_id = roleId,
                    email = string.IsNullOrWhiteSpace(email) ? null : email,
                    email_group = string.IsNullOrWhiteSpace(emailGroup) ? null : emailGroup,
                    is_active = isActive,
                    created_by = name,
                    created_date = DateTimeHelper.NowUnspecified
                });
            }

            await _s1context.SaveChangesAsync();
            return (true, "Authorization saved.");
        }
    }
}
