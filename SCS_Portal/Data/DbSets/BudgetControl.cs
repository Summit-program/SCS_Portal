using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnExpensesModel>        TrnExpenses        { get; set; }
        public DbSet<TrnExpenseVersionModel>  TrnExpenseVersion  { get; set; }
        public DbSet<MasMapGlDeptModel>       MasMapGlDept       { get; set; }
    }
}
