using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    public class TrnLoginModel : BaseModel
    {
        [Key]
        public int login_id { get; set; }
        public string? emp_id { get; set; }
        public DateTime login_datetime { get; set; }
        public string? login_ip_address { get; set; }
        public string? login_user_agent { get; set; }
        public string? login_browser { get; set; }
        public string? login_os { get; set; }
        public string? login_device_type { get; set; }
        public bool login_is_success { get; set; }
        public string? login_fail_reason { get; set; }
    }
}
