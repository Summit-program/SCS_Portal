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
                var siblingIds = siblings
                    .Select(s => s.budget_item_id)
                    .ToList();
                var siblingRows = siblingIds.Count == 0
                    ? new List<MasBudgetItemRowModel>()
                    : await _s1context.MasBudgetItemRow
                        .AsNoTracking()
                        .Where(r =>
                            siblingIds.Contains(r.budget_item_id)
                            && r.budget_item_row_isactive)
                        .OrderBy(r => r.budget_item_id)
                        .ThenBy(r => r.budget_item_row_order)
                        .ThenBy(r => r.budget_item_row_id)
                        .ToListAsync();
                var rowConfigsByItemId = siblingRows
                    .GroupBy(r => r.budget_item_id)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(r => new BudgetItemRowConfig
                        {
                            Unit = r.budget_item_unit,
                            Kind = r.budget_item_kind,
                            Color = r.budget_item_color,
                            Indent = r.budget_item_indent,
                            R = r.budget_item_row_r
                        }).ToList());

                List<BudgetItemRowConfig> GetSiblingRows(MasBudgetItemModel item)
                    => rowConfigsByItemId.TryGetValue(item.budget_item_id, out var rows)
                        ? rows
                        : new List<BudgetItemRowConfig>();

                var lastTotalIndex = -1;
                for (var idx = 0; idx < siblings.Count; idx++)
                    if (GetSiblingRows(siblings[idx]).Any(r => r.Kind == "total"))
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
                var newItemRowConfigs = new List<BudgetItemRowConfig>();
                if (precedingSibling != null)
                {
                    var templateRows = GetSiblingRows(precedingSibling)
                        .Select(row => new BudgetItemRowConfig
                        {
                            Unit = row.Unit,
                            Kind = row.Kind,
                            Color = row.Color,
                            Indent = row.Indent,
                            R = row.R
                        })
                        .ToList();
                    if (templateRows.Count > 0 && templateRows[0].Kind != "sub" && templateRows[0].Kind != "total")
                    {
                        var nextR =
                            (await _s1context.MasBudgetItemRow
                                .AsNoTracking()
                                .Where(r =>
                                    r.budget_item_row_isactive
                                    && r.budget_item_row_r.HasValue)
                                .Select(r => r.budget_item_row_r)
                                .MaxAsync() ?? 0) + 1;

                        foreach (var row in templateRows)
                            row.R = nextR++;
                        newItemRowConfigs = templateRows;
                    }
                }

                var item = new MasBudgetItemModel
                {
                    budget_category_id = categoryId,
                    budget_item_name = itemName,
                    budget_item_displayorder = insertOrder,
                    budget_item_isactive = true,
                    created_by = creatorName,
                    created_date = now,
                    modified_by = null,
                    modified_date = null
                };

                _s1context.MasBudgetItem.Add(item);
                await _s1context.SaveChangesAsync();

                // Keep newly created items on the normalized row path immediately. If there was
                // no usable sibling template, create one stable generic row instead of relying on
                // GetPdPlan's temporary JSON fallback. Odoo mapping is intentionally left empty
                // until Accounting configures the item's source.
                if (newItemRowConfigs.Count == 0)
                {
                    newItemRowConfigs.Add(new BudgetItemRowConfig
                    {
                        Unit = string.Empty,
                        Kind = "data",
                        Indent = 0,
                        R = item.budget_item_id * 100 + 1
                    });
                }

                _s1context.MasBudgetItemRow.AddRange(
                    newItemRowConfigs.Select((row, index) =>
                    {
                        var isCalculated = string.Equals(
                            row.Unit?.Trim(),
                            "Price/Pcs",
                            StringComparison.OrdinalIgnoreCase);

                        return new MasBudgetItemRowModel
                        {
                            budget_item_id = item.budget_item_id,
                            budget_item_row_r = row.R,
                            budget_item_row_order = index + 1,
                            budget_item_unit = row.Unit ?? string.Empty,
                            budget_item_kind = row.Kind ?? "data",
                            budget_item_color = row.Color,
                            budget_item_indent = row.Indent,
                            budget_item_iscalculated = isCalculated,
                            calculation_key = isCalculated ? "BAHT_DIV_PCS" : null,
                            actual_source_type = null,
                            odoo_mapping_code = null,
                            budget_item_row_isactive = true,
                            created_by = creatorName,
                            created_date = now
                        };
                    }));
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
