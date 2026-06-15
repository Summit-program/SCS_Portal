using SCS_Portal.Constants;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public HashSet<string> GetPersonEffectivePermCodes(string personCode)
        {
            var userInfo = _tigercontext.PNT_Person
                .Where(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true)
                .Select(p => new
                {
                    p.PersonID,
                    IsGA = _tigercontext.PNM_Dept.Any(d => d.deptID == p.deptID && d.deptName == AppConstants.Departments.GA),
                    IsApprover = _tigercontext.TAM_ApproveGroup.Any(g => g.personid1 == p.PersonID),
                    IsScrapChecker = _tigercontext.PNM_Position.Any(
                        pos => pos.PositionID == p.PositionID
                            && (pos.PositionNameE == AppConstants.Positions.Leader
                             || pos.PositionNameE == AppConstants.Positions.Manager
                             || pos.PositionNameE == AppConstants.Positions.Supervisor))
                }).FirstOrDefault();

            if (userInfo == null) return new();

            var explicitRoleId = _s1context.MasAuthorize
                .Where(a => a.personID == userInfo.PersonID && a.is_active == true)
                .Select(a => a.role_id).FirstOrDefault();

            var roleIds = new List<int>();
            if (explicitRoleId != null)    roleIds.Add(explicitRoleId.Value);
            if (userInfo.IsGA)             roleIds.Add(AppConstants.RoleIds.GA);
            if (userInfo.IsApprover)       roleIds.Add(AppConstants.RoleIds.Approver);
            if (userInfo.IsScrapChecker)   roleIds.Add(AppConstants.RoleIds.ScrapChecker);

            var rolePerms = roleIds.Count > 0
                ? _s1context.MasRolePermission
                    .Where(rp => roleIds.Contains(rp.role_id) && rp.is_allowed)
                    .Select(rp => rp.permission_code).ToHashSet()
                : new HashSet<string>();

            var personOverrides = _s1context.MasPersonPermission
                .Where(pp => pp.personID == userInfo.PersonID && !pp.permission_code.StartsWith("item:"))
                .Select(pp => new { pp.permission_code, pp.is_allowed }).ToList();

            foreach (var o in personOverrides.Where(o => o.is_allowed))
                rolePerms.Add(o.permission_code);
            foreach (var o in personOverrides.Where(o => !o.is_allowed))
                rolePerms.Remove(o.permission_code);

            return rolePerms;
        }
    }
}
