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
    }
}
