using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class CreateBudgetItemRequest
    {
        public int CategoryId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)>
            CreateBudgetItemAsync(
                int categoryId,
                string name,
                string employeeId)
        {
            try
            {
                if (categoryId <= 0)
                    return (false, "Invalid category.");

                var itemName = name?.Trim();

                if (string.IsNullOrWhiteSpace(itemName))
                    return (false, "Item name is required.");

                var category =
                    await _s1context.MasBudgetCategory
                        .AsNoTracking()
                        .FirstOrDefaultAsync(category =>
                            category.budget_category_id == categoryId);

                if (category == null)
                    return (false, "Category not found.");

                if (!category.budget_category_isactive)
                    return (
                        false,
                        "Activate the category before adding an item.");

                var normalizedName = itemName.ToUpper();

                var duplicateExists =
                    await _s1context.MasBudgetItem.AnyAsync(
                        item =>
                            item.budget_category_id == categoryId
                            && item.budget_item_name.ToUpper()
                                == normalizedName);

                if (duplicateExists)
                {
                    return (
                        false,
                        "An item with this name already exists in the category.");
                }

                var currentMaximumOrder =
                    await _s1context.MasBudgetItem
                        .Where(item =>
                            item.budget_category_id == categoryId)
                        .MaxAsync(item =>
                            item.budget_item_displayorder)
                    ?? 0;

                var creatorName =
                    await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var item = new MasBudgetItemModel
                {
                    budget_category_id = categoryId,
                    budget_item_name = itemName,
                    budget_item_displayorder =
                        currentMaximumOrder + 1,
                    budget_item_isactive = true,
                    created_by = creatorName,
                    created_date = DateTimeHelper.NowUnspecified,
                    modified_by = null,
                    modified_date = null
                };

                _s1context.MasBudgetItem.Add(item);
                await _s1context.SaveChangesAsync();

                return (true, "Item created successfully.");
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