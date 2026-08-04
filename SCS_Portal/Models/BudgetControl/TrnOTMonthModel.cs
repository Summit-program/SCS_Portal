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
        // _hours/_amount allow 4 decimal places — the explicit TypeName is required
        // because EF Core's default decimal mapping on SQL Server is decimal(18,2),
        // which would silently truncate the last two digits on every save.
        // _man/_manplan are headcount and stay INT (a whole number of people).
        public int?     ot_month_plan_man { get; set; }
        public int?     ot_month_plan_manplan { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_plan_hours { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_plan_amount { get; set; }

        // ── Actual ────────────────────────────────────────────────────────────
        public int?     ot_month_actual_man { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_actual_hours { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_actual_amount { get; set; }

        /// Excel "Avg.. Man" — average attendance for the month. Deliberately NOT derived from
        /// the weekly rows: a department can report the same headcount every week and still
        /// carry a different average here, so it is stored (and imported) on its own.
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_avg_man { get; set; }

        // ── Freeze Snapshot ───────────────────────────────────────────────────
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_actual_freeze_hours { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_month_actual_freeze_amount { get; set; }

        // ── Remark ────────────────────────────────────────────────────────────
        /// Free-text "Comment Actual <MON>" shown on the Monthly Overview tab (HR-editable).
        public string? ot_month_remark { get; set; }

        /// Free-text "Comment <MON> vs <PREV> revised" — the second comment column on the
        /// Monthly Overview tab, explaining this month's plan against the previous month's
        /// revised one. Same 255-char limit and same "blank never overwrites" import rule.
        public string? ot_month_remark_compare { get; set; }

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
