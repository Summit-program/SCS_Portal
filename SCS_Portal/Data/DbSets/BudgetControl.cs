using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnExpensesModel>        TrnExpenses        { get; set; }
        public DbSet<TrnExpenseVersionModel>  TrnExpenseVersion  { get; set; }
        public DbSet<MasMapGlDeptModel>       MasMapGlDept       { get; set; }
        public DbSet<MasBudgetCategoryModel>  MasBudgetCategory  { get; set; }
        public DbSet<MasBudgetItemModel>      MasBudgetItem      { get; set; }
        public DbSet<MasBudgetItemRowModel>   MasBudgetItemRow   { get; set; }
        public DbSet<MasBudgetItemRowMappingModel> MasBudgetItemRowMapping { get; set; }
        public DbSet<MasBudgetItemEditDeptModel> MasBudgetItemEditDept { get; set; }
        public DbSet<MasExpensePlanFreezeModel> MasExpensePlanFreeze { get; set; }

        // ── Sale & PD Plan ────────────────────────────────────────────────────
        public DbSet<TrnBudgetMonthModel>        TrnBudgetMonth        { get; set; }
        public DbSet<TrnBudgetMonthVersionModel> TrnBudgetMonthVersion { get; set; }
        public DbSet<TrnBudgetWeekModel>         TrnBudgetWeek         { get; set; }
        public DbSet<TrnBudgetWeekVersionModel>  TrnBudgetWeekVersion  { get; set; }

        // ── OT ────────────────────────────────────────────────────────────────
        public DbSet<TrnOTMonthModel>        TrnOTMonth        { get; set; }
        public DbSet<TrnOTMonthVersionModel> TrnOTMonthVersion { get; set; }
        public DbSet<TrnOTWeekModel>         TrnOTWeek         { get; set; }
        public DbSet<TrnOTWeekVersionModel>  TrnOTWeekVersion  { get; set; }
        public DbSet<MasMapOtDeptGroupModel> MasMapOtDeptGroup { get; set; }
    }
}
