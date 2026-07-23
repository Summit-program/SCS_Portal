using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class CreateBudgetItemRequest
    {
        public int CategoryId { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<string> EditDeptCodes { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)>
            CreateBudgetItemAsync(
                int categoryId,
                string name,
                List<string>? editDeptCodes,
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

                await using var transaction = await _s1context.Database.BeginTransactionAsync();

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

                var siblings =
                    await _s1context.MasBudgetItem
                        .Where(item =>
                            item.budget_category_id == categoryId)
                        .OrderBy(item => item.budget_item_displayorder)
                        .ToListAsync();

                var currentMaximumOrder =
                    siblings.Count == 0
                        ? 0
                        : siblings.Max(item => item.budget_item_displayorder) ?? 0;

                var creatorName =
                    await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;
                var normalizedEditDeptCodes = PdPlanDeptOwnership.NormalizeCodes(editDeptCodes);

                // A category's "Total" (and any per-block sub-total, e.g. Section 5's Tool/
                // Labor/COGS/Sale&Admin blocks) sums the rows sitting above it — see
                // util.section1Triplets / deriveSection5 in PDPlan.cshtml. Appending the new item
                // after a Total would leave it out of that roll-up, so it always goes in right
                // before the LAST Total in the category instead (for a category with several
                // Total blocks, e.g. Section 5, this lands the new item in the final block —
                // still a guess which block it belongs in, but never invisible to every Total).
                // precedingSibling (the item right before the insertion point) doubles as the
                // template for the new item's row shape.
                var lastTotalIndex = -1;
                for (var idx = 0; idx < siblings.Count; idx++)
                    if (ParseBudgetItemRows(siblings[idx].budget_item_rows).Any(r => r.Kind == "total"))
                        lastTotalIndex = idx;

                var totalItem = lastTotalIndex >= 0 ? siblings[lastTotalIndex] : null;
                var precedingSibling =
                    lastTotalIndex > 0 ? siblings[lastTotalIndex - 1]
                    : lastTotalIndex < 0 && siblings.Count > 0 ? siblings[^1]
                    : null;

                int insertOrder;
                if (totalItem != null)
                {
                    insertOrder = totalItem.budget_item_displayorder ?? (currentMaximumOrder + 1);
                    foreach (var sibling in siblings.Where(s => (s.budget_item_displayorder ?? 0) >= insertOrder))
                    {
                        sibling.budget_item_displayorder = (sibling.budget_item_displayorder ?? 0) + 1;
                        sibling.modified_by = creatorName;
                        sibling.modified_date = now;
                    }
                }
                else
                {
                    insertOrder = currentMaximumOrder + 1;
                }

                // Copy the preceding sibling's Unit/Kind/Color/Indent shape (fresh R per row) so a
                // new line matches its block's layout immediately — e.g. adding to Sale Forecast
                // gets the same Pcs/Baht/Price/Pcs rows as "SCS Part" — instead of falling back to
                // GetPdPlan.cs's generic single blank row. Skipped for a sub-header/Total itself
                // (not a normal data shape to copy) or when there's no sibling to copy from.
                string? newItemRows = null;
                if (precedingSibling != null)
                {
                    var templateRows = ParseBudgetItemRows(precedingSibling.budget_item_rows);
                    if (templateRows.Count > 0 && templateRows[0].Kind != "sub" && templateRows[0].Kind != "total")
                    {
                        var allRowsText =
                            await _s1context.MasBudgetItem
                                .AsNoTracking()
                                .Select(i => i.budget_item_rows)
                                .ToListAsync();
                        var nextR = allRowsText
                            .SelectMany(ParseBudgetItemRows)
                            .Select(r => r.R ?? 0)
                            .DefaultIfEmpty(0)
                            .Max() + 1;

                        foreach (var row in templateRows)
                            row.R = nextR++;
                        newItemRows = SerializeBudgetItemRows(templateRows);
                    }
                }

                var item = new MasBudgetItemModel
                {
                    budget_category_id = categoryId,
                    budget_item_name = itemName,
                    budget_item_displayorder = insertOrder,
                    budget_item_isactive = true,
                    budget_item_rows = newItemRows,
                    created_by = creatorName,
                    created_date = now,
                    modified_by = null,
                    modified_date = null
                };

                _s1context.MasBudgetItem.Add(item);
                await _s1context.SaveChangesAsync();

                if (normalizedEditDeptCodes.Count > 0)
                {
                    _s1context.MasBudgetItemEditDept.AddRange(
                        normalizedEditDeptCodes.Select(code => new MasBudgetItemEditDeptModel
                        {
                            budget_item_id = item.budget_item_id,
                            budget_item_edit_dept_code = code,
                            budget_item_edit_dept_isactive = true,
                            created_by = creatorName,
                            created_date = now
                        }));
                    await _s1context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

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
