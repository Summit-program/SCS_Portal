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
        public int expense_year { get; set; }
        public int expense_month { get; set; }
        public int map_gl_dept_id { get; set; }
        public decimal expense_plan { get; set; }
        public decimal expense_actual { get; set; }
        public decimal? expense_actual_freeze { get; set; }
        public string? expense_remark { get; set; }
        public bool expense_isfrozen { get; set; }
        public string? frozen_by { get; set; }
        public DateTime? frozen_date { get; set; }
        public bool expense_isactive { get; set; }
        [ForeignKey(nameof(map_gl_dept_id))]
        public MasMapGlDeptModel? MapGlDept { get; set; }
    }
}
