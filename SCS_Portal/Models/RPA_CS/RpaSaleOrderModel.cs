using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.RPA_CS
{
    public class RpaSaleOrderModel : BaseModel
    {
        [Key]
        public int rpa_so_id { get; set; }
        public string? rpa_so_name { get; set; }
        public bool? rpa_so_is_success { get; set; }
        public string? rpa_so_error_log { get; set; }
    }
}
