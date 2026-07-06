using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("TrnOTWeek")]
    public class TrnOTWeekModel : BaseModel
    {
        [Key]
        public int ot_week_id { get; set; }

        /// FK → TrnOTMonth
        public int ot_month_id { get; set; }

        /// Week number within the month (1–4).
        public int? ot_week_no { get; set; }

        /// Start date of this week (set by HR/Accounting).
        public DateTime? ot_week_start_date { get; set; }

        /// End date of this week (set by HR/Accounting).
        public DateTime? ot_week_end_date { get; set; }

        // ── Plan ──────────────────────────────────────────────────────────────
        public int? ot_week_plan_man { get; set; }
        public int? ot_week_plan_manplan { get; set; }
        public int? ot_week_plan_hours { get; set; }
        public decimal? ot_week_plan_amount { get; set; }

        // ── Actual ────────────────────────────────────────────────────────────
        public int? ot_week_actual_man { get; set; }
        public int? ot_week_actual_hours { get; set; }
        public decimal? ot_week_actual_amount { get; set; }

        public string? ot_week_remark { get; set; }

        public bool? ot_week_isactive { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        [ForeignKey(nameof(ot_month_id))]
        public TrnOTMonthModel? Month { get; set; }

        public ICollection<TrnOTWeekVersionModel> Versions { get; set; } = new List<TrnOTWeekVersionModel>();
    }
}
