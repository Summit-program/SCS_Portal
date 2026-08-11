using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.PMCheckSheet
{
    public class TrnCheckSheetModel : BaseModel
    {
        [Key]
        public int check_sheet_id { get; set; }
        public int map_work_center_id { get; set; }
        public DateTime check_sheet_datetime { get; set; }
        public string? check_sheet_inspector_id { get; set; }
        public string check_sheet_status { get; set; } = "pending";
        public string? check_sheet_approved_by { get; set; }
        public DateTime? check_sheet_approved_on { get; set; }
        public string? check_sheet_remark { get; set; }
    }
}
