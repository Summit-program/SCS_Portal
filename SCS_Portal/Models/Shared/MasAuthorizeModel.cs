using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    public class MasAuthorizeModel : BaseModel
    {
        [Key]
        public decimal personID { get; set; }
        public string? role { get; set; }
        public string? email { get; set; }
        public string? email_group { get; set; }
        public string? token { get; set; }
        public bool? is_active { get; set; }
    }
}
