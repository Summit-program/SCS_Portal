using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.BudgetControl
{
 
    public class MasMapGlDeptModel : BaseModel
    {
        [Key]
        public int map_gl_dept_id { get; set; }

        /// GL account code (e.g. 74800). Used to fetch description from Odoo.
        public string account_code { get; set; } = string.Empty;

        /// Department combo code — used for department filtering.
        public string? dept_cmb2code { get; set; }

        public bool map_gl_dept_isactive { get; set; }
    }
}
