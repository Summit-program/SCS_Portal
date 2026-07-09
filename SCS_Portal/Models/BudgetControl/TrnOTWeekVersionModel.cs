using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("TrnOTWeekVersion")]
    public class TrnOTWeekVersionModel : BaseModel
    {
        [Key]
        public int ot_week_version_id { get; set; }

        /// FK → TrnOTWeek
        public int ot_week_id { get; set; }

        /// FK → TrnOTMonthVersion (links week revision to its parent month revision).
        public int ot_month_version_id { get; set; }

        public int? ot_week_version_no { get; set; }

        /// "Initial" | "Revision"
        public string? ot_week_version_type { get; set; }

        // ── Revised Plan Values ───────────────────────────────────────────────
        // _hours/_amount are decimal(18,4); _man/_manplan stay INT (headcount).
        public int?     ot_week_version_plan_man { get; set; }
        public int?     ot_week_version_plan_manplan { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_week_version_plan_hours { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal? ot_week_version_plan_amount { get; set; }

        public string? ot_week_version_remark { get; set; }

        /// True = this is the current active revision.
        public bool? ot_week_version_iscurrent { get; set; }

        public bool? ot_week_version_isactive { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        [ForeignKey(nameof(ot_week_id))]
        public TrnOTWeekModel? Week { get; set; }
    }
}
