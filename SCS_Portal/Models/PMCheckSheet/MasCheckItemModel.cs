using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.PMCheckSheet
{
    public class MasCheckItemModel : BaseModel
    {
        [Key]
        public int check_item_id { get; set; }
        public scrap_dept check_item_dept { get; set; }
        public int? map_work_center_id { get; set; }
        public int? check_item_no { get; set; }
        public string check_item_name { get; set; } = string.Empty;
        public string? check_item_standard { get; set; }
        public bool check_item_require_photo { get; set; }
        public string? check_item_frequency { get; set; }
        public int? check_item_sort_order { get; set; }
        public bool check_item_isactive { get; set; } = true;
    }
}
