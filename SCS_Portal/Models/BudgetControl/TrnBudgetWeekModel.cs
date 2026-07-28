using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    /// One week (1–4) of a budget item's month. Week dates are set via "Set Weeks"
    /// (Accounting) and stamped identically onto every budget item's matching week row,
    /// so the whole month shares one date range per week — same arrangement as TrnOTWeek.
    [Table("TrnBudgetWeek")]
    public class TrnBudgetWeekModel : BaseModel
    {
        [Key]
        public int budget_week_id { get; set; }

        /// FK → TrnBudgetMonth
        public int budget_month_id { get; set; }

        /// Week number within the month (1–4).
        public int budget_week_no { get; set; }

        public DateTime? budget_week_start_date { get; set; }
        public DateTime? budget_week_end_date { get; set; }

        public decimal? budget_week_plan { get; set; }
        public decimal? budget_week_actual { get; set; }
        public decimal? budget_week_actual_override { get; set; }
        public decimal? budget_week_actual_freeze { get; set; }

        [MaxLength(255)]
        public string? budget_week_remark { get; set; }

        public bool budget_week_isfrozen { get; set; }
        public string? frozen_by { get; set; }
        public DateTime? frozen_date { get; set; }

        public bool budget_week_isactive { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        [ForeignKey(nameof(budget_month_id))]
        public TrnBudgetMonthModel? Month { get; set; }
    }
}
