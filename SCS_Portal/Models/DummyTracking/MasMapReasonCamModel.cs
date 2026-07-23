using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.DummyTracking
{
    public class MasMapReasonCamModel : BaseModel
    {
        [Key]
        public int reason_cam_id { get; set; }
        public string reason_cam_name { get; set; } = string.Empty;
        public string reason_cam_desc { get; set; } = string.Empty;
        public int? reason_cam_sort_order { get; set; }
        public bool reason_cam_isactive { get; set; }
    }
}
