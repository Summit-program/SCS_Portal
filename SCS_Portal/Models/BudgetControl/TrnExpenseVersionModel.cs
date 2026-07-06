using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{
    public class TrnExpenseVersionModel : BaseModel
    {
        [Key]
        public int expense_version_id { get; set; }
        public int expense_id { get; set; }
        public int? expense_version_no { get; set; }
        public string? expense_version_type { get; set; }
        public decimal expense_version_plan { get; set; }
        public string? expense_version_remark { get; set; }
        public bool expense_version_iscurrent { get; set; }
        [ForeignKey(nameof(expense_id))]
        public TrnExpensesModel? Expense { get; set; }
    }
}
