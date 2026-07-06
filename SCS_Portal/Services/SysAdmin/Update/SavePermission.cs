using SCS_Portal.Models.Permission;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService
    {
        public async Task<(bool success, string message)> SavePermissionAsync(
            string permCode, string permName, string menuModuleLabel,
            string? description, bool isActive, string empId)
        {
            var name = await GetEmployeeNameAsync(empId);
            var existing = await _s1context.MasPermission.FindAsync(permCode);
            if (existing != null)
            {
                existing.permission_name = permName;
                existing.menu_module_label = menuModuleLabel;
                existing.permission_description = description;
                existing.permission_isactive = isActive;
                existing.modified_by = name;
                existing.modified_date = DateTimeHelper.NowUnspecified;
            }
            else
            {
                _s1context.MasPermission.Add(new Models.Permission.MasPermissionModel
                {
                    permission_code = permCode,
                    permission_name = permName,
                    menu_module_label = menuModuleLabel,
                    permission_description = description,
                    permission_isactive = isActive,
                    created_by = name,
                    created_date = DateTimeHelper.NowUnspecified
                });
            }

            await _s1context.SaveChangesAsync();
            return (true, "Permission saved.");
        }
    }
}
