using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)>
            SaveBudgetCategorySettingsAsync(
                SaveBudgetCategorySettingsRequest request,
                string employeeId)
        {
            try
            {
                var rows = request?.Categories;

                if (rows == null || rows.Count == 0)
                    return (false, "No category settings to save.");

                var requestedIds = rows
                    .Select(row => row.CategoryId)
                    .ToList();

                if (requestedIds.Any(id => id <= 0))
                    return (false, "Invalid category ID.");

                if (requestedIds.Distinct().Count() != requestedIds.Count)
                    return (false, "Duplicate category IDs were submitted.");

                if (rows.Any(row => row.Items == null))
                    return (false, "Invalid item settings.");

                var requestedItemIds = rows.SelectMany(row => row.Items).Select(item => item.ItemId).ToList();

                if (requestedItemIds.Any(id => id <= 0))
                    return (false, "Invalid item ID.");

                if (requestedItemIds.Distinct().Count() != requestedItemIds.Count)
                    return (false, "Duplicate item IDs were submitted.");

                var categories = await _s1context.MasBudgetCategory
                    .ToListAsync();

                var databaseIds = categories
                    .Select(category => category.budget_category_id)
                    .OrderBy(id => id)
                    .ToList();

                var submittedIds = requestedIds
                    .OrderBy(id => id)
                    .ToList();

                if (!databaseIds.SequenceEqual(submittedIds))
                {
                    return (
                        false,
                        "The category list has changed. Reload the page and try again.");
                }

                var items = await _s1context.MasBudgetItem.ToListAsync();
                var databaseItemIds = items
                    .Select(item => item.budget_item_id)
                    .OrderBy(id => id)
                    .ToList();

                var submittedItemIds = requestedItemIds
                    .OrderBy(id => id)
                    .ToList();

                if (!databaseItemIds.SequenceEqual(submittedItemIds))
                {
                    return (false, "The item list has changed. Reload the page and try again.");
                }

                var submittedItemCategories = rows
                    .SelectMany(category => category.Items.Select(item => new { item.ItemId, category.CategoryId }))
                    .ToDictionary(item => item.ItemId, item => item.CategoryId);

                if (items.Any(item => !submittedItemCategories.TryGetValue(item.budget_item_id, out var categoryId) || categoryId != item.budget_category_id))
                {
                    return (false, "Items cannot be moved between categories.");
                }

                var itemById = items.ToDictionary(item => item.budget_item_id);

                var categoryById = categories.ToDictionary(category => category.budget_category_id);

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var now = DateTimeHelper.NowUnspecified;

                for (var index = 0; index < rows.Count; index++)
                {
                    var submitted = rows[index];
                    var category = categoryById[submitted.CategoryId];

                    // Array position becomes display order.
                    category.budget_category_displayorder = index + 1;
                    category.budget_category_isactive = submitted.IsActive;
                    category.modified_by = modifierName;
                    category.modified_date = now;

                    for (var itemIndex = 0; itemIndex < submitted.Items.Count; itemIndex++)
                    {
                        var submittedItem = submitted.Items[itemIndex];
                        var item = itemById[submittedItem.ItemId];

                        item.budget_item_displayorder = itemIndex + 1;
                        item.budget_item_isactive = submittedItem.IsActive;
                        item.modified_by = modifierName;
                        item.modified_date = now;
                    }    
                }

                await _s1context.SaveChangesAsync();

                return (true, "Category and item settings saved successfully.");
            }
            catch (Exception ex)
            {
                return (
                    false,
                    ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}