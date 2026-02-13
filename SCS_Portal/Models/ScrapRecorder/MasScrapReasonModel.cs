using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.ScrapRecorder
{
    public class MasScrapReasonModel : BaseModel
    {
        [Key]
        public int scrap_reason_id { get; set; }
        public string? scrap_reason_name { get; set; }
        public string? scrap_reason_dept { get; set; }
        public string? scrap_reason_category { get; set; }
    }
}
