using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    /// Sale &amp; PD Plan figures for one budget item in one month — the PD-Plan counterpart of
    /// TrnOTMonth (keyed by budget_item_id where OT is keyed by dept_cmb2code).
    [Table("TrnBudgetMonth")]
    public class TrnBudgetMonthModel : BaseModel
    {
        [Key]
        public int budget_month_id { get; set; }

        public int budget_year { get; set; }

        /// Budget month (1–12).
        public int budget_month_no { get; set; }

        /// FK → MasBudgetItem
        public int budget_item_id { get; set; }

        /// Which worksheet row (PdPlanRow.R) of the item this Plan value belongs to — items
        /// with multiple editable rows (e.g. Pcs + Baht + Price sub-rows) get one TrnBudgetMonth
        /// row per R instead of sharing a single value across all of them. 0 = legacy rows
        /// saved before this column existed (no specific row).
        public int budget_item_row_r { get; set; }

        public decimal? budget_month_plan { get; set; }
        public decimal? budget_month_actual { get; set; }
        public decimal? budget_month_actual_freeze { get; set; }

        [MaxLength(255)]
        public string? budget_month_remark { get; set; }

        /// Free-text comment for the "This Month vs Last Month" tab (PD Plan tab "cmp"), kept
        /// apart from Month Total's — that one is a property of the current plan revision and
        /// lives on TrnBudgetMonthVersion.budget_month_version_remark. This one explains the
        /// month against the previous one, so it belongs to the month itself and survives a
        /// revision. Same column as OT's ot_month_remark_compare, same 255-char limit.
        [MaxLength(255)]
        public string? budget_month_remark_compare { get; set; }

        public bool budget_month_isfrozen { get; set; }
        public string? frozen_by { get; set; }
        public DateTime? frozen_date { get; set; }

        public bool budget_month_isactive { get; set; }

        // ── Navigation ────────────────────────────────────────────────────────
        public ICollection<TrnBudgetWeekModel> Weeks { get; set; } = new List<TrnBudgetWeekModel>();
    }
}
