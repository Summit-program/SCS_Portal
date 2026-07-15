using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<List<BudgetCategoryManagementModel>>
            GetBudgetCategoriesForManageAsync()
        {
            return await _s1context.MasBudgetCategory
                .AsNoTracking()
                .OrderBy(c =>
                    c.budget_category_displayorder ?? int.MaxValue)
                .ThenBy(c => c.budget_category_id)
                .Select(c => new BudgetCategoryManagementModel
                {
                    CategoryId = c.budget_category_id,
                    CategoryName = c.budget_category_name,
                    DisplayOrder =
                        c.budget_category_displayorder ?? 0,
                    IsActive = c.budget_category_isactive,

                    Items = _s1context.MasBudgetItem
                        .Where(i =>
                            i.budget_category_id == c.budget_category_id)
                        .OrderBy(i =>
                            i.budget_item_displayorder ?? int.MaxValue)
                        .ThenBy(i => i.budget_item_id)
                        .Select(i => new BudgetItemManagementModel
                        {
                            ItemId = i.budget_item_id,
                            ItemName = i.budget_item_name,
                            DisplayOrder =
                                i.budget_item_displayorder ?? 0,
                            IsActive = i.budget_item_isactive
                        })
                        .ToList()
                })
                .ToListAsync();
        }   
    }
}