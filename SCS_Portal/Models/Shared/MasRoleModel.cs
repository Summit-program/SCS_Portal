using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Shared
{
    public class MasRoleModel
    {
        [Key]
        public int role_id { get; set; }
        public string role_name { get; set; } = string.Empty;
        public bool role_isactive { get; set; } = true;
        public string? created_by { get; set; }
        public DateTime created_date { get; set; }
        public string? modified_by { get; set; }
        public DateTime? modified_date { get; set; }

        public ICollection<MasRolePermissionModel> RolePermissions { get; set; } = new List<MasRolePermissionModel>();
    }
}
