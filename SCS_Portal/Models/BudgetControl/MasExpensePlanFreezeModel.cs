using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.BudgetControl
{
    [Table("MasExpensePlanFreeze")]
    public class MasExpensePlanFreezeModel
    {
        [Key]
        public int Year { get; set; }

        public bool IsPlanFrozen { get; set; }
        public string? FrozenBy { get; set; }
        public DateTime? FrozenDate { get; set; }
    }
}
