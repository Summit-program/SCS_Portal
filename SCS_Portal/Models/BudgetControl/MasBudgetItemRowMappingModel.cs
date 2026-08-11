using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{
    // Doesn't inherit BaseModel: a mapping row is never edited in place (a changed mapping means
    // deleting the old row and inserting a new one), so modified_by/modified_date have nothing to
    // record here. The columns do exist on the table as of
    // 2026-08-11_BudgetMaster_ReorderColumns.sql — they are deliberately left unmapped, and EF
    // binds by name, so the extra columns simply stay null.
    [Table("MasBudgetItemRowMapping")]
    public class MasBudgetItemRowMappingModel
    {
        [Key]
        public int mapping_id { get; set; }

        public int budget_item_row_id { get; set; }

        [MaxLength(100)]
        public string mapping_type { get; set; } = string.Empty;

        [MaxLength(200)]
        public string mapping_code { get; set; } = string.Empty;

        public string? created_by { get; set; }
        public DateTime created_date { get; set; }

        [ForeignKey(nameof(budget_item_row_id))]
        public MasBudgetItemRowModel? BudgetItemRow { get; set; }
    }
}
