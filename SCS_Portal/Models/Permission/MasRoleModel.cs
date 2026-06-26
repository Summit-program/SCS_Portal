using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Permission
{
    public class MasRoleModel : BaseModel
    {
        [Key]
        public int role_id { get; set; }
        public string role_name { get; set; } = string.Empty;
        public bool role_isactive { get; set; } = true;
        public ICollection<MasRolePermissionModel> RolePermissions { get; set; } = new List<MasRolePermissionModel>();
    }
}
