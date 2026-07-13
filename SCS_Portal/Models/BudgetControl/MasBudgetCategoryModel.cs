using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("MasBudgetCategory")]
    public class MasBudgetCategoryModel : BaseModel
    {
        [Key]
        public int budget_category_id { get; set; }
        public string budget_category_name { get; set; } = string.Empty;
        public int? budget_category_displayorder { get; set; }
        public bool budget_category_isactive { get; set; }
    }
}
