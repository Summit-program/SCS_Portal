using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.DummyTracking
{
    public class MasDummyCameraModel : BaseModel
    {
        [Key]
        public int dummy_camera_id { get; set; }
        public string dummy_camera_name { get; set; } = string.Empty;
        public int dummy_camera_image_slot { get; set; } // 1-6 → TrnDummyTracking.image1-6
        public int? dummy_camera_sort_order { get; set; }
        public bool dummy_camera_isactive { get; set; } = true;
    }
}
