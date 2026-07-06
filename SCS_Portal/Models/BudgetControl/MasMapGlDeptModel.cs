using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{ 
    public class MasMapGlDeptModel : BaseModel
    {
        [Key]
        public int map_gl_dept_id { get; set; }
        public string account_code { get; set; } = string.Empty; 
        public string? dept_cmb2code { get; set; }
        public bool map_gl_dept_isactive { get; set; }
    }
}
