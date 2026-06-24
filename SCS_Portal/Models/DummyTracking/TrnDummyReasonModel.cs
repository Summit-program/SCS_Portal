using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.DummyTracking
{
    public class TrnDummyReasonModel : BaseModel
    {
        [Key]
        public int dummy_reason_id { get; set; }
        public int dummy_tracking_id { get; set; }
        public int reason_cam_id { get; set; }
    }
}
