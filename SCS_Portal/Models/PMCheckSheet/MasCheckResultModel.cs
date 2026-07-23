using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.PMCheckSheet
{
    public class MasCheckResultModel : BaseModel
    {
        [Key]
        public int check_result_id { get; set; }
        public string check_result_symbol { get; set; } = string.Empty;
        public string? check_result_name { get; set; }
        public string? check_result_desc { get; set; }
        public bool? check_result_can_produce { get; set; }
        public int? check_result_sort_order { get; set; }
        public bool check_result_isactive { get; set; } = true;
    }
}
