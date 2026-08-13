using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public class SaveBudgetItemSettingsRow
    {
        public int ItemId { get; set; }
        public bool IsActive { get; set; }
        public List<string> EditDeptCodes { get; set; } = new();
    }

    public class SaveBudgetCategorySettingsRow
    {
        public int CategoryId { get; set; }
        public bool IsActive { get; set; }
        public string? EditDeptCode { get; set; }
        public List<SaveBudgetItemSettingsRow> Items { get; set; } = new();
    }

    public class SaveBudgetCategorySettingsRequest
    {
        public List<SaveBudgetCategorySettingsRow> Categories { get; set; } = new();
    }

    public partial class PdPlanService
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

                await using var transaction = await _s1context.Database.BeginTransactionAsync();

                var requestedItemIds = rows.SelectMany(row => row.Items).Select(item => item.ItemId).ToList();

                if (requestedItemIds.Any(id => id <= 0))
                    return (false, "Invalid item ID.");

                if (requestedItemIds.Distinct().Count() != requestedItemIds.Count)
                    return (false, "Duplicate item IDs were submitted.");

                var categories = await _s1context.MasBudgetCategory
                    .ToListAsync();

                var editDepartmentMappings = await _s1context.MasBudgetItemEditDept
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
                    category.budget_category_edit_dept_code = PdPlanDeptOwnership.NormalizeCode(submitted.EditDeptCode);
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

                        var requestedCodes = PdPlanDeptOwnership.NormalizeCodes(submittedItem.EditDeptCodes);
                        var existingMappings = editDepartmentMappings
                            .Where(m => m.budget_item_id == item.budget_item_id)
                            .ToList();
                        if (existingMappings.Count > 0)
                            _s1context.MasBudgetItemEditDept.RemoveRange(existingMappings);

                        if (requestedCodes.Count > 0)
                        {
                            _s1context.MasBudgetItemEditDept.AddRange(
                                requestedCodes.Select(code => new MasBudgetItemEditDeptModel
                                {
                                    budget_item_id = item.budget_item_id,
                                    budget_item_edit_dept_code = code,
                                    budget_item_edit_dept_isactive = true,
                                    created_by = modifierName,
                                    created_date = now
                                }));
                        }
                    }    
                }

                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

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
