using System.ComponentModel.DataAnnotations;
using SCS_Portal.Models.Base;

namespace SCS_Portal.Models.BudgetControl
{
    public class MasExpensePlanFreezeModel : BaseModel
    {
        [Key]
        public int Year { get; set; }

        public bool IsPlanFrozen { get; set; }
        public string? FrozenBy { get; set; }
        public DateTime? FrozenDate { get; set; }
    }
}
