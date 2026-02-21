using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.ScrapRecorder
{
    public class TrnScrapModel : BaseModel
    {
        [Key]
        public int scrap_id { get; set; }
        public int map_work_center_id { get; set; }
        public DateTime scrap_date { get; set; }
        public scrap_status scrap_status { get; set; }
        public string? scrap_part { get; set; }
        public string? scrap_lot { get; set; }
        public string? scrap_woc { get; set; }
        public scrap_category scrap_category { get; set; }
        public decimal? scrap_total_weight { get; set; }
        public decimal? scrap_tare_weight { get; set; }
        public decimal? scrap_tray_weight { get; set; }
        public decimal? scrap_weight { get; set; }
        public decimal? scrap_ng_weight { get; set; }
        public decimal? scrap_ng_quantity { get; set; }
        public string? scrap_reason { get; set; }
        public string? scrap_container_id { get; set; }
        public string? scrap_remark { get; set; }
        public string scrap_emp_id { get; set; } = string.Empty;
        public string? scrap_image_entry { get; set; }
        public string? scrap_emp_id_checker { get; set; }
        public string? scrap_image_checker { get; set; }
        public bool scrap_print { get; set; }
        public string? scrap_memo { get; set; }
        public bool? scrap_isdiscard { get; set; }
        public DateTime? scrap_ng_discard_date { get; set; }
    }
    public class ScrapPrintModel
    {
        public int ScrapId { get; set; }
        public string ScrapNo { get; set; } = string.Empty;
        public DateTime ScrapDate { get; set; }
        public string Department { get; set; } = string.Empty;
        public string Machine { get; set; } = string.Empty;
        public string PartName { get; set; } = string.Empty;
        public string Lot { get; set; } = string.Empty;
        public string WOC { get; set; } = string.Empty;
        public decimal? ScrapNGWeight { get; set; }
        public decimal? NGQuantity { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string Remark { get; set; } = string.Empty;
        public string RecordedBy { get; set; } = string.Empty;
        public string ApprovedBy { get; set; } = string.Empty;
    }
}
