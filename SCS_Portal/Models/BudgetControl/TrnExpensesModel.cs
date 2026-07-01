using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;


namespace SCS_Portal.Models.BudgetControl
{
    [Table("TrnExpense")]
    public class TrnExpensesModel : BaseModel
    {
        [Key]
        public int expense_id { get; set; }

        /// Budget year (e.g. 2026).
        public int expense_year { get; set; }

        /// Budget month (1–12).
        public int expense_month { get; set; }

        /// <FK → MasMapGlDept — links this row to an account + department.
        public int map_gl_dept_id { get; set; }

        /// Planned budget amount (Budget column).
        public decimal expense_plan { get; set; }

        /// Actual expense synced from Odoo (Actual column).
        public decimal expense_actual { get; set; }

        /// Frozen snapshot of actuals (read-only after freeze).
        public decimal? expense_actual_freeze { get; set; }

        /// User comment / remark (Comment column — inline editable).
        public string? expense_remark { get; set; }

        public bool expense_isfrozen { get; set; }

        public string? frozen_by { get; set; }

        public DateTime? frozen_date { get; set; }

        public bool expense_isactive { get; set; }

        // Navigation properties
        [ForeignKey(nameof(map_gl_dept_id))]
        public MasMapGlDeptModel? MapGlDept { get; set; }
    }
}
