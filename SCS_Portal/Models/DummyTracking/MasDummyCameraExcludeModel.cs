using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.DummyTracking
{
    // One row = "this machine does NOT have this camera".
    // No rows for a machine = it has every camera (new machines/cameras need no setup).
    public class MasDummyCameraExcludeModel : BaseModel
    {
        [Key]
        public int dummy_camera_exclude_id { get; set; }
        public int map_work_center_id { get; set; }
        public int dummy_camera_id { get; set; }
    }
}
