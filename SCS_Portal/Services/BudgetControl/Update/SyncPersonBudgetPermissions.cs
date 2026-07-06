using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        // Upserts this person's MasPersonPermission rows for the Budget Control menu items
        // to match their current Tiger HR department (Accounting/HR). This runs every time
        // the person hits any BudgetControlController action (see BudgetControlController's
        // OnActionExecutionAsync override), so that once synced, the generic, unconditional
        // HasPermission()-based sidebar/menu filtering in BaseController — which already
        // runs on every page, not just Budget Control ones — shows/hides these items
        // correctly everywhere, without any Budget-specific code in BaseController.
        public async Task SyncPersonBudgetPermissionsAsync(string employeeId)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employeeId && p.ResignStatus == true && p.ChkDeletePerson == true)
                .Select(p => new { p.PersonID })
                .FirstOrDefaultAsync();

            if (person == null) return;

            var isAccounting = await IsAccountingUserAsync(employeeId);
            var isHr         = await IsHrUserAsync(employeeId);

            var desired = new Dictionary<string, bool>
            {
                [BudgetPermissionCodes.Summary]      = isAccounting,
                [BudgetPermissionCodes.AccountSetup] = isAccounting,
                [BudgetPermissionCodes.OtPlan]       = isHr || isAccounting,
                [BudgetPermissionCodes.OtDashboard]  = isHr || isAccounting,
            };

            var codes = desired.Keys.ToList();
            var existing = await _s1context.MasPersonPermission
                .Where(pp => pp.personID == person.PersonID && codes.Contains(pp.permission_code))
                .ToListAsync();

            foreach (var (code, allowed) in desired)
            {
                var row = existing.FirstOrDefault(e => e.permission_code == code);
                if (row == null)
                {
                    _s1context.MasPersonPermission.Add(new MasPersonPermissionModel
                    {
                        personID        = person.PersonID,
                        permission_code = code,
                        is_allowed      = allowed
                    });
                }
                else if (row.is_allowed != allowed)
                {
                    row.is_allowed = allowed;
                }
            }

            await _s1context.SaveChangesAsync();
        }
    }
}
