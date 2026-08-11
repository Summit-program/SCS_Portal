using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.PMCheckSheet
{
    public class TrnCheckSheetDetailModel : BaseModel
    {
        [Key]
        public int check_sheet_detail_id { get; set; }
        public int check_sheet_id { get; set; }
        public int check_item_id { get; set; }
        public string? check_sheet_detail_result { get; set; }
        public string? check_sheet_detail_image { get; set; }
        public string? check_sheet_detail_remark { get; set; }
    }
}
