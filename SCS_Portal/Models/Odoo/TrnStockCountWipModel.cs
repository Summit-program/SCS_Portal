using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Odoo
{
    [Table("TrnStockCountWip")]
    public class TrnStockCountWipModel : BaseModel
    {
        [Key]
        public int stock_count_wip_id { get; set; }
        public int stock_count_wip_tag { get; set; }

        [MaxLength(20)]
        public string stock_count_wip_item { get; set; } = "";

        public int stock_count_wip_qty { get; set; }

        [MaxLength(10)]
        public string stock_count_wip_lot { get; set; } = "";

        [MaxLength(20)]
        public string? stock_count_wip_mo { get; set; }
        public string? stock_count_wip_remark { get; set; }
    }
}
