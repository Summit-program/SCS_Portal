using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.VisitorRequest
{
    public class TrnVisitorMaterialModel : BaseModel
    {
        [Key]
        public int visitor_material_id { get; set; }
        public int visitor_request_id { get; set; }
        public string visitor_material_name { get; set; } = string.Empty;
        public string? visitor_material_category { get; set; }
        public string? visitor_material_model { get; set; }
        public int visitor_material_qty { get; set; } = 1;
        public string? visitor_material_image { get; set; }
        public string visitor_material_direction { get; set; } = string.Empty;   // 'in' / 'out'
        public DateTime? visitor_material_expected_return_date { get; set; }

        // security OUT check (per item)
        public string? visitor_material_out_status { get; set; }            // match / mismatch (null = not checked)
        public string? visitor_material_out_note { get; set; }
        public DateTime? visitor_material_checked_out_datetime { get; set; }

        // return (per item)
        public bool visitor_material_is_returned { get; set; }
        public DateTime? visitor_material_actual_return_datetime { get; set; }
    }
}
