using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.BudgetControl
{
    public class MasMapOtDeptGroupModel : BaseModel
    {
        [Key]
        public int map_ot_dept_group_id { get; set; }

        /// Department combo code — FK to PNM_Dept.dept_cmb2code.
        [Required]
        public string dept_cmb2code { get; set; } = string.Empty;

        /// Short display label shown on the OT tables (e.g. "DL & WH").
        [Required]
        public string ot_dept_shortname { get; set; } = string.Empty;

        /// Group section the department is rendered under (e.g. "Office-Admin").
        [Required]
        public string ot_group_name { get; set; } = string.Empty;

        /// Controls both department order and group order (rows fetched ORDER BY this).
        public int ot_sortorder { get; set; }

        public bool map_ot_dept_group_isactive { get; set; } = true;
    }
}
