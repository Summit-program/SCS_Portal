using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("MasBudgetItemRow")]
    public class MasBudgetItemRowModel : BaseModel
    {
        [Key]
        public int budget_item_row_id { get; set; }

        public int budget_item_id { get; set; }

        public int? budget_item_row_r { get; set; }

        public int budget_item_row_order { get; set; }

        [MaxLength(100)]
        public string budget_item_unit { get; set; } = string.Empty;

        [MaxLength(50)]
        public string budget_item_kind { get; set; } = "data";

        [MaxLength(50)]
        public string? budget_item_color { get; set; }

        public int budget_item_indent { get; set; }

        public bool budget_item_iscalculated { get; set; }

        [MaxLength(100)]
        public string? calculation_key { get; set; }

        [MaxLength(100)]
        public string? actual_source_type { get; set; }

        [MaxLength(100)]
        public string? odoo_mapping_code { get; set; }

        public bool budget_item_row_isactive { get; set; }

        [ForeignKey(nameof(budget_item_id))]
        public MasBudgetItemModel? BudgetItem { get; set; }
    }
}
