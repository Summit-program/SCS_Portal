using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<List<BudgetCategoryManagementModel>>
            GetBudgetCategoriesForManageAsync()
        {
            var allCategories = await _s1context.MasBudgetCategory
                .AsNoTracking()
                .OrderBy(c => c.budget_category_displayorder ?? int.MaxValue)
                .ThenBy(c => c.budget_category_id)
                .ToListAsync();

            var allItems = await _s1context.MasBudgetItem
                .AsNoTracking()
                .OrderBy(i => i.budget_category_id)
                .ThenBy(i => i.budget_item_displayorder ?? int.MaxValue)
                .ThenBy(i => i.budget_item_id)
                .ToListAsync();

            // Reuse the sheet layout to find, for every item, the first row it anchors — the
            // editor uses this to tell apart items that intentionally share a display name
            // (e.g. several "Total" rows), without touching the name stored in the DB.
            var anchorRByItemId = new Dictionary<int, int>();
            foreach (var section in BuildSectionsFromDb(allCategories, allItems, activeOnly: false))
            {
                foreach (var row in section.Rows)
                {
                    if (row.ParentItemId is int itemId && !anchorRByItemId.ContainsKey(itemId))
                        anchorRByItemId[itemId] = row.R;
                }
            }

            var itemsByCategory = allItems
                .GroupBy(i => i.budget_category_id)
                .ToDictionary(g => g.Key, g => g.ToList());

            return allCategories
                .Select(c => new BudgetCategoryManagementModel
                {
                    CategoryId = c.budget_category_id,
                    CategoryName = c.budget_category_name,
                    DisplayOrder = c.budget_category_displayorder ?? 0,
                    IsActive = c.budget_category_isactive,

                    Items = (itemsByCategory.TryGetValue(c.budget_category_id, out var categoryItems)
                            ? categoryItems
                            : new List<MasBudgetItemModel>())
                        .Select(i => new BudgetItemManagementModel
                        {
                            ItemId = i.budget_item_id,
                            ItemName = i.budget_item_name,
                            DisplayOrder = i.budget_item_displayorder ?? 0,
                            IsActive = i.budget_item_isactive,
                            AnchorR = anchorRByItemId.TryGetValue(i.budget_item_id, out var r) ? r : (int?)null,
                            Rows = ParseBudgetItemRows(i.budget_item_rows)
                        })
                        .ToList()
                })
                .ToList();
        }
    }
}