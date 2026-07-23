using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public ManagePersonPermVM GetManagePersonPermVM()
        {
            var permissions = _s1context.MasPermission
                .Where(p => p.permission_isactive)
                .OrderBy(p => p.menu_module_label)
                .ThenBy(p => p.permission_name)
                .ToList();

            var groups = permissions
                .GroupBy(p => p.menu_module_label ?? "Other")
                .Select(g => new PermissionGroupVM
                {
                    Label = g.Key,
                    Permissions = g.ToList()
                }).ToList();

            // People who have at least one override
            var overridesByPerson = _s1context.MasPersonPermission
                .GroupBy(pp => pp.personID)
                .Select(g => new
                {
                    PersonID       = g.Key,
                    GrantCount     = g.Count(pp =>  pp.is_allowed && !pp.permission_code.StartsWith("item:")),
                    DenyCount      = g.Count(pp => !pp.is_allowed && !pp.permission_code.StartsWith("item:")),
                    MenuBlockCount = g.Count(pp => !pp.is_allowed &&  pp.permission_code.StartsWith("item:"))
                }).ToList();

            var personIds = overridesByPerson.Select(x => x.PersonID).ToList();
            var persons   = _tigercontext.PNT_Person
                .Where(p => personIds.Contains(p.PersonID))
                .ToDictionary(p => p.PersonID);

            var peopleWithOverrides = overridesByPerson
                .Select(x =>
                {
                    persons.TryGetValue(x.PersonID, out var p);
                    return new PersonWithOverridesVM
                    {
                        PersonID       = x.PersonID,
                        PersonCode     = p?.PersonCode ?? x.PersonID.ToString(),
                        EmployeeName   = ((p?.FnameE ?? "") + " " + (p?.LnameE ?? "")).Trim(),
                        GrantCount     = x.GrantCount,
                        DenyCount      = x.DenyCount,
                        MenuBlockCount = x.MenuBlockCount
                    };
                })
                .OrderBy(x => x.EmployeeName)
                .ToList();

            var modules = _s1context.MasMenuModule
                .Where(m => m.menu_module_isactive)
                .OrderBy(m => m.menu_module_sort_order)
                .Include(m => m.MenuItems)
                .ToList();

            return new ManagePersonPermVM
            {
                Groups = groups,
                PeopleWithOverrides = peopleWithOverrides,
                Modules = modules
            };
        }

        public Dictionary<string, string> GetPersonPermissions(string personCode)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);
            if (person == null) return new();

            return _s1context.MasPersonPermission
                .Where(pp => pp.personID == person.PersonID && !pp.permission_code.StartsWith("item:"))
                .ToDictionary(
                    pp => pp.permission_code,
                    pp => pp.is_allowed ? "grant" : "deny"
                );
        }
    }
}
