using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("TrnOTMonth")]
    public class TrnOTMonthModel : BaseModel
    {
        [Key]
        public int ot_month_id { get; set; }

        /// Budget year (e.g. 2026).
        public int? ot_month_budget_year { get; set; }

        /// Budget month (1–12).
        public int? ot_month_budget_month { get; set; }

        /// Department code — FK to PNM_Dept.dept_cmb2code.
        [Required]
        public string dept_cmb2code { get; set; } = string.Empty;

        // ── Plan ──────────────────────────────────────────────────────────────
        public int? ot_month_plan_man { get; set; }
        public int? ot_month_plan_manplan { get; set; }
        public int? ot_month_plan_hours { get; set; }
        public decimal? ot_month_plan_amount { get; set; }

        // ── Actual ────────────────────────────────────────────────────────────
        public int? ot_month_actual_man { get; set; }
        public int? ot_month_actual_hours { get; set; }
        public decimal? ot_month_actual_amount { get; set; }

        // ── Freeze Snapshot ───────────────────────────────────────────────────
        public int? ot_month_actual_freeze_hours { get; set; }
        public decimal? ot_month_actual_freeze_amount { get; set; }

        // ── Remark ────────────────────────────────────────────────────────────
        public string? ot_month_remark { get; set; }

        // ── Freeze ────────────────────────────────────────────────────────────
        public bool? ot_month_isfrozen { get; set; }
        public string? ot_month_frozenby { get; set; }
        public DateTime? ot_month_frozendate { get; set; }

        public bool? ot_month_isactive { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        public ICollection<TrnOTWeekModel> Weeks { get; set; } = new List<TrnOTWeekModel>();
        public ICollection<TrnOTMonthVersionModel> Versions { get; set; } = new List<TrnOTMonthVersionModel>();
    }
}
