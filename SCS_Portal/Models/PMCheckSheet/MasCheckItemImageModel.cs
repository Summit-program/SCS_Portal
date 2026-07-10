using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.PMCheckSheet
{
    public class MasCheckItemImageModel : BaseModel
    {
        [Key]
        public int check_item_image_id { get; set; }
        public int check_item_id { get; set; }
        public string? check_item_image_path { get; set; }
        public string? check_item_image_caption { get; set; }
        public int? check_item_image_sort_order { get; set; }
    }
}
