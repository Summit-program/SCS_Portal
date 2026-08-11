using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("MasExpensePlanFreeze")]
    public class MasExpensePlanFreezeModel : BaseModel
    {
        [Key]
        public int Year { get; set; }

        public bool IsPlanFrozen { get; set; }
        public string? FrozenBy { get; set; }
        public DateTime? FrozenDate { get; set; }
    }
}
