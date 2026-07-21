using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    /// Current/revised Plan value for a TrnBudgetWeek row — the "Plan" the PD Plan worksheet
    /// shows for a Week 1-4 tab. Not FK-linked to TrnBudgetMonthVersion (weeks and the month
    /// version each roll forward independently); the month total is instead re-summed from
    /// these rows on every save. Exactly one row per budget_week_id has
    /// budget_week_version_iscurrent = true at any time.
    [Table("TrnBudgetWeekVersion")]
    public class TrnBudgetWeekVersionModel : BaseModel
    {
        [Key]
        public int budget_week_version_id { get; set; }

        /// FK → TrnBudgetWeek
        public int budget_week_id { get; set; }

        public int budget_week_version_no { get; set; }

        /// "Initial" | "Revision"
        [MaxLength(20)]
        public string? budget_week_version_type { get; set; }

        public decimal? budget_week_version_plan { get; set; }

        [MaxLength(255)]
        public string? budget_week_version_remark { get; set; }

        /// True = this is the current active revision.
        public bool budget_week_version_iscurrent { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        [ForeignKey(nameof(budget_week_id))]
        public TrnBudgetWeekModel? Week { get; set; }
    }
}
