using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("MasBudgetItemEditDept")]
    public class MasBudgetItemEditDeptModel : BaseModel
    {
        [Key]
        public int budget_item_edit_dept_id { get; set; }
        public int budget_item_id { get; set; }
        public string budget_item_edit_dept_code { get; set; } = string.Empty;
        public bool budget_item_edit_dept_isactive { get; set; }
    }
}
