using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Controllers;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SaveAuthorizeAsync(string personCode, int roleId, string? email, string? emailGroup, bool isActive, string empId)
        {
            var person = _tigercontext.PNT_Person.FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true);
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
                existing.modified_date = DateTime.Now;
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
                    created_date = DateTime.Now
                });
            }

            await _s1context.SaveChangesAsync();

            // Invalidate permission cache — role change must take effect on next request
            var current = _cache.GetOrCreate(BaseController.PermVersionKey, e =>
            {
                e.Priority = CacheItemPriority.NeverRemove;
                return 0;
            });
            _cache.Set(BaseController.PermVersionKey, current + 1,
                new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });

            return (true, "Authorization saved.");
        }
    }
}
