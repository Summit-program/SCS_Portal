using SCS_Portal.Models.Permission;
namespace SCS_Portal.Models.Shared
{
    // ── Manage Permissions ──────────────────────────────────────
    public class PermissionMatrixVM
    {
        public List<MasRoleModel> Roles { get; set; } = new();
        public List<PermissionGroupVM> Groups { get; set; } = new();
        public HashSet<string> AllowedKeys { get; set; } = new(); // "{role_id}_{permission_code}"
        public List<MasPermissionModel> AllPermissions { get; set; } = new();
        public List<string> MenuModuleLabels { get; set; } = new();
    }

    public class PermissionGroupVM
    {
        public string Label { get; set; } = string.Empty;
        public List<MasPermissionModel> Permissions { get; set; } = new();
    }

    public class TogglePermissionRequest
    {
        public int role_id { get; set; }
        public string permission_code { get; set; } = string.Empty;
        public bool is_allowed { get; set; }
    }

    public class ItemOrderItem
    {
        public int menu_item_id { get; set; }
        public int sort_order { get; set; }
    }

    public class ModuleOrderItem
    {
        public int menu_module_id { get; set; }
        public int sort_order { get; set; }
    }

    // ── Manage Menu ─────────────────────────────────────────────
    public class ManageMenuVM
    {
        public List<MasMenuModuleModel> Modules { get; set; } = new();
        public List<MasMenuItemModel> Items { get; set; } = new();
        public List<MasPermissionModel> Permissions { get; set; } = new();
        public List<MasNotificationModel> Notifications { get; set; } = new();   // dropdown source for menu_*_notification
    }

    // ── Manage Authorize ────────────────────────────────────────
    public class ManageAuthorizeVM
    {
        public List<AuthorizeRowVM> Rows { get; set; } = new();
        public List<MasRoleModel> Roles { get; set; } = new();
    }

    public class AuthorizeRowVM
    {
        public decimal PersonID { get; set; }
        public string PersonCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public int? RoleId { get; set; }
        public string? RoleName { get; set; }
        public string? Email { get; set; }
        public string? EmailGroup { get; set; }
        public bool IsActive { get; set; }
    }

    public class EmployeeSearchResultVM
    {
        public decimal personID { get; set; }
        public string? personCode { get; set; }
        public string? name { get; set; }
    }

    // ── Manage Person Permissions ───────────────────────────────
    public class ManagePersonPermVM
    {
        public List<PermissionGroupVM> Groups { get; set; } = new();
        public List<PersonWithOverridesVM> PeopleWithOverrides { get; set; } = new();
        public List<MasMenuModuleModel> Modules { get; set; } = new();
    }

    public class PersonWithOverridesVM
    {
        public decimal PersonID { get; set; }
        public string PersonCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public int GrantCount { get; set; }
        public int DenyCount { get; set; }
        public int MenuBlockCount { get; set; }
    }

    public class TogglePersonPermRequest
    {
        public string person_code { get; set; } = string.Empty;
        public string permission_code { get; set; } = string.Empty;
        public string state { get; set; } = "default"; // "default" | "grant" | "deny"
    }

    public class ToggleMenuItemBlockRequest
    {
        public string person_code { get; set; } = string.Empty;
        public int menu_item_id { get; set; }
        public bool blocked { get; set; }
    }

    // ── Manage Department Permissions ───────────────────────────
    public class ManageDeptPermVM
    {
        public List<PermissionGroupVM> Groups { get; set; } = new();
        public List<DeptWithOverridesVM> DeptsWithOverrides { get; set; } = new();
        public List<DeptOptionVM> AllDepts { get; set; } = new();
    }

    public class DeptOptionVM
    {
        public string DeptId { get; set; } = string.Empty;      // Cmb2ID as string (matches resolver)
        public string Cmb2Code { get; set; } = string.Empty;    // full Tiger code, e.g. "06IT"
        public string DeptDisplay { get; set; } = string.Empty; // stripped, e.g. "IT"
        public string DeptName { get; set; } = string.Empty;
    }

    public class DeptWithOverridesVM
    {
        public string DeptId { get; set; } = string.Empty;
        public string Cmb2Code { get; set; } = string.Empty;
        public string DeptDisplay { get; set; } = string.Empty;
        public string DeptName { get; set; } = string.Empty;
        public int GrantCount { get; set; }
        public int DenyCount { get; set; }
    }

    public class ToggleDeptPermRequest
    {
        public string dept_id { get; set; } = string.Empty;
        public string permission_code { get; set; } = string.Empty;
        public string state { get; set; } = "default"; // "default" | "grant" | "deny"
    }
}
