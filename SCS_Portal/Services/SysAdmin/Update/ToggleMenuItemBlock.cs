using SCS_Portal.Models.Permission;
using SCS_Portal.Constants;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public HashSet<int> GetPersonMenuBlocks(string personCode)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);
            if (person == null) return new();

            return _s1context.MasPersonPermission
                .Where(pp => pp.personID == person.PersonID
                          && !pp.is_allowed
                          && pp.permission_code.StartsWith("item:"))
                .Select(pp => pp.permission_code)
                .AsEnumerable()
                .Select(code => int.TryParse(code.Substring(5), out var id) ? id : -1)
                .Where(id => id > 0)
                .ToHashSet();
        }

        public async Task<(bool success, string message)> ToggleMenuItemBlockAsync(
            string personCode, int menuItemId, bool blocked, string empId)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);
            if (person == null) return (false, "Employee not found.");

            var syntheticCode = $"item:{menuItemId}";
            var existing = await _s1context.MasPersonPermission.FindAsync(person.PersonID, syntheticCode);

            if (blocked)
            {
                if (existing == null)
                {
                    var name = await GetEmployeeNameAsync(empId);
                    _s1context.MasPersonPermission.Add(new MasPersonPermissionModel
                    {
                        personID        = person.PersonID,
                        permission_code = syntheticCode,
                        is_allowed      = false,
                        created_by      = name,
                        created_date    = DateTimeHelper.NowUnspecified
                    });
                }
            }
            else
            {
                if (existing != null)
                    _s1context.MasPersonPermission.Remove(existing);
            }

            await _s1context.SaveChangesAsync();
            return (true, "Saved.");
        }
    }
}
