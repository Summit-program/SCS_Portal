using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("MasBudgetItem")]
    public class MasBudgetItemModel : BaseModel
    {
        [Key]
        public int budget_item_id { get; set; }
        public int budget_category_id { get; set; }
        public string budget_item_name { get; set; } = string.Empty;
        public int? budget_item_displayorder { get; set; }
        public bool budget_item_isactive { get; set; }

        // JSON array of BudgetItemRowConfig (Unit/Kind/Color/Indent/R) — one PdPlanRow per
        // entry, first entry carries the item's label. This is the source of truth for every
        // item's worksheet row(s), legacy and new alike.
        public string? budget_item_rows { get; set; }

        // Count of blank spacer rows to insert on the PD Plan sheet immediately after this
        // item's rows (0/null = none). Spacers aren't owned by any item, so this is the
        // closest equivalent — a count (not just a flag) because when this item is Inactive
        // and gets filtered out of the render, its spacer count rolls forward onto the next
        // visible item instead of disappearing (see BuildSectionsFromDb).
        public byte? budget_item_spacer_after { get; set; }
    }
}
