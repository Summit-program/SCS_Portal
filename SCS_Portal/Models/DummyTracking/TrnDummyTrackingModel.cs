using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.DummyTracking
{
    public class TrnDummyTrackingModel : BaseModel
    {
        [Key]
        public int dummy_tracking_id { get; set; }
        public int map_work_center_id { get; set; }
        public DateTime dummy_tracking_date { get; set; }
        public string? dummy_tracking_part { get; set; }
        public string? dummy_tracking_lot { get; set; }
        public int? dummy_tracking_qty { get; set; }
        public string dummy_tracking_adjuster_id { get; set; } = string.Empty;
        public string dummy_tracking_operator_id { get; set; } = string.Empty;
        public bool dummy_tracking_result { get; set; }
        public string dummy_tracking_status { get; set; } = "pending";
        public string? dummy_tracking_approved_by { get; set; }
        public DateTime? dummy_tracking_approved_on { get; set; }
        public string? dummy_tracking_image1 { get; set; }
        public string? dummy_tracking_image2 { get; set; }
        public string? dummy_tracking_image3 { get; set; }
        public string? dummy_tracking_image4 { get; set; }
        public string? dummy_tracking_image5 { get; set; }
        public string? dummy_tracking_image6 { get; set; }
        public string? dummy_tracking_remark { get; set; }
    }
}
