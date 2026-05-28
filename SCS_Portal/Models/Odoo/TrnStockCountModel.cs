using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Odoo
{
    [Table("TrnStockCount")]
    public class TrnStockCountModel : BaseModel
    {
        [Key]
        public int stock_count_id { get; set; }
        public int? stock_count_tag { get; set; }
        public string? stock_count_default_code { get; set; }
        public string? stock_count_part_name { get; set; }
        public string? stock_count_location { get; set; }
        public string? stock_count_lot { get; set; }
        public int? stock_count_qty { get; set; }
        public int? stock_count_box_qty { get; set; }
        public string? stock_count_package_type { get; set; }
        public string? stock_count_size { get; set; }
        public string? stock_count_color { get; set; }
        public int? stock_count_leftover { get; set; }
        public string? stock_count_remark { get; set; }
    }
}
