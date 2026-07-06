using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Permission
{
    public class MasPermissionModel : BaseModel
    {
        [Key]
        public string permission_code { get; set; } = string.Empty;
        public string permission_name { get; set; } = string.Empty;
        public string menu_module_label { get; set; } = string.Empty;
        public string? permission_description { get; set; }
        public bool permission_isactive { get; set; } = true;

        public ICollection<MasRolePermissionModel> RolePermissions { get; set; } = new List<MasRolePermissionModel>();
    }
}
