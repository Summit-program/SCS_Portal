using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    /// Current/revised Plan value for a TrnBudgetMonth row — the "Plan" the PD Plan worksheet
    /// shows for the Month Total tab, kept distinct from TrnBudgetMonth.budget_month_plan
    /// (the "Before Revised" baseline, never touched once set). Exactly one row per
    /// budget_month_id has budget_month_version_iscurrent = true at any time.
    [Table("TrnBudgetMonthVersion")]
    public class TrnBudgetMonthVersionModel : BaseModel
    {
        [Key]
        public int budget_month_version_id { get; set; }

        /// FK → TrnBudgetMonth
        public int budget_month_id { get; set; }

        public int budget_month_version_no { get; set; }

        /// "Initial" | "Revision"
        [MaxLength(20)]
        public string? budget_month_version_type { get; set; }

        public decimal? budget_month_version_plan { get; set; }

        [MaxLength(255)]
        public string? budget_month_version_remark { get; set; }

        /// True = this is the current active revision.
        public bool budget_month_version_iscurrent { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        [ForeignKey(nameof(budget_month_id))]
        public TrnBudgetMonthModel? Month { get; set; }
    }
}
