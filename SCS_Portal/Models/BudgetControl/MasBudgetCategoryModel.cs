using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.BudgetControl
{
    public class MasBudgetCategoryModel : BaseModel
    {
        [Key]
        public int budget_category_id { get; set; }
        public string budget_category_name { get; set; } = string.Empty;
        public int? budget_category_displayorder { get; set; }
        public bool budget_category_isactive { get; set; }
        // Normalized department code (for example "MK") allowed to edit this category.
        // NULL keeps an existing category open until an owner is assigned.
        public string? budget_category_edit_dept_code { get; set; }
    }
}
