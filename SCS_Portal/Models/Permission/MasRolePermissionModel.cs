using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Permission
{
    public class MasRolePermissionModel : BaseModel
    {
        public int role_id { get; set; }
        public string permission_code { get; set; } = string.Empty;
        public bool is_allowed { get; set; } = true;

        public MasRoleModel? Role { get; set; }
        public MasPermissionModel? Permission { get; set; }
    }
}
