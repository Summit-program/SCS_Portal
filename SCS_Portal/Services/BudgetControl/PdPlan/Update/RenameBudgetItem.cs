using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public class RenameBudgetItemRequest
    {
        public int ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public partial class PdPlanService
    {
        public async Task<(bool success, string message)>
            RenameBudgetItemAsync(
                int itemId,
                string name,
                string employeeId)
        {
            try
            {
                var itemName = name?.Trim();

                if (string.IsNullOrWhiteSpace(itemName))
                    return (false, "Item name is required.");

                var item = await _s1context.MasBudgetItem
                    .FirstOrDefaultAsync(i => i.budget_item_id == itemId);

                if (item == null)
                    return (false, "Item not found.");

                var normalizedName = itemName.ToUpper();

                // saveItemName() on the client always resubmits the current name alongside every
                // units/mapping save, not just genuine renames — so an unchanged name must be a
                // no-op. Otherwise two items that legitimately share a display name (e.g. items
                // 93/1011, both "Other expenses" in Category 5 — same pattern as Bonus/
                // Depreciation, Steps 5-7) can never be saved at all, even when the name itself
                // isn't changing.
                if (string.Equals(itemName, item.budget_item_name?.Trim(), StringComparison.OrdinalIgnoreCase))
                    return (true, "Item name unchanged.");

                var duplicateExists = await _s1context.MasBudgetItem.AnyAsync(
                    i =>
                        i.budget_item_id != itemId
                        && i.budget_category_id == item.budget_category_id
                        && i.budget_item_name.ToUpper() == normalizedName);

                if (duplicateExists)
                {
                    return (
                        false,
                        "An item with this name already exists in the category.");
                }

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                item.budget_item_name = itemName;
                item.modified_by = modifierName;
                item.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();

                return (true, "Item renamed successfully.");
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
