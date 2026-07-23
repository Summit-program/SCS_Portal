using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.Permission
{
    public class MasPersonPermissionModel : BaseModel
    {
        public decimal personID { get; set; }
        public string permission_code { get; set; } = string.Empty;
        public bool is_allowed { get; set; }
    }
}
