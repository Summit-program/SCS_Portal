using System.ComponentModel.DataAnnotations;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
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

        public bool budget_item_row_isactive { get; set; }

        public MasBudgetItemModel? BudgetItem { get; set; }
    }
}
