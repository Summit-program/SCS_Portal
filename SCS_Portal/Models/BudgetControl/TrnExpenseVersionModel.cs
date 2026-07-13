using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{

    public class TrnExpenseVersionModel : BaseModel
    {
        [Key]
        public int expense_version_id { get; set; }

        /// FK → TrnExpensesModel
        public int expense_id { get; set; }

        public int? expense_version_no { get; set; }

        /// 'Revision' | 'Initial' (or other values)
        public string? expense_version_type { get; set; }

        /// The revised plan amount (Budget Rev.).
        public decimal expense_version_amount { get; set; }

        public string? expense_version_remark { get; set; }

        /// True = this is the current active revision.
        public bool expense_version_iscurrent { get; set; }

        // Navigation property (optional — for Include queries)
        [ForeignKey(nameof(expense_id))]
        public TrnExpensesModel? Expense { get; set; }
    }
}
