using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.ScrapRecorder
{
    public class MasMapWorkCenterModel : BaseModel
    {
        [Key]
        public int map_work_center_id { get; set; }
        public string map_work_center_machine { get; set; } = string.Empty;
        public scrap_dept map_work_center_dept { get; set; }
    }
}
