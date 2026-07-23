using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.Permission
{
    // Department-level permission grant/deny. Lowest precedence in the resolver:
    // person > role > dept (see BaseController.EnsurePermsLoaded).
    public class MasDepartmentPermissionModel : BaseModel
    {
        public int dept_perm_id { get; set; }
        public string dept_id { get; set; } = string.Empty;   // Tiger PNM_Cmb2.Cmb2ID (PNT_Person.deptID) as string
        public string? cmb2code { get; set; }                 // denormalized dept code label, e.g. "06IT"
        public string permission_code { get; set; } = string.Empty;
        public bool is_allow { get; set; }
    }
}
