using SCS_Portal.Models.Permission;
using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> TogglePersonPermAsync(
            string personCode, string permissionCode, string state, string empId)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);
            if (person == null) return (false, "Employee not found.");

            var name = await GetEmployeeNameAsync(empId);
            var existing = await _s1context.MasPersonPermission.FindAsync(person.PersonID, permissionCode);

            if (state == "default")
            {
                if (existing != null)
                    _s1context.MasPersonPermission.Remove(existing);
            }
            else
            {
                var isAllowed = state == "grant";
                if (existing == null)
                {
                    _s1context.MasPersonPermission.Add(new MasPersonPermissionModel
                    {
                        personID        = person.PersonID,
                        permission_code = permissionCode,
                        is_allowed      = isAllowed,
                        created_by      = name,
                        created_date    = DateTimeHelper.NowUnspecified
                    });
                }
                else
                {
                    existing.is_allowed    = isAllowed;
                    existing.modified_by   = name;
                    existing.modified_date = DateTimeHelper.NowUnspecified;
                }
            }

            await _s1context.SaveChangesAsync();
            return (true, "Saved.");
        }
    }
}
