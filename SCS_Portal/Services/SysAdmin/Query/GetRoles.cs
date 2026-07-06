using SCS_Portal.Models.Permission;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public List<MasRoleModel> GetRoles()
        {
            return _s1context.MasRole
                .OrderBy(r => r.role_id)
                .ToList();
        }
    }
}
