using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class UpdateBudgetItemUnitsRequest
    {
        public int ItemId { get; set; }
        public List<BudgetItemRowConfig> Rows { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        // The editor only lets an admin change each row's Unit (and add/remove rows) — Kind,
        // Color, Indent and R are round-tripped from whatever GetBudgetCategoriesForManageAsync
        // handed back (carried in hidden data-attributes on the client), so a rename/unit tweak
        // on a legacy-migrated item never downgrades its worksheet role (e.g. a "total"/"metric"
        // kind, an "ng" color, or its pinned R) back to generic data-row defaults. Only rows a
        // user newly adds via the editor arrive with no Kind/Color/R set — those get sensible
        // defaults ("data" kind, no color unless Baht, fresh R) purely because BudgetItemRowConfig
        // itself defaults that way, not because this method special-cases anything.
        public async Task<(bool success, string message)>
            UpdateBudgetItemUnitsAsync(
                int itemId,
                List<BudgetItemRowConfig> rows,
                string employeeId)
        {
            try
            {
                if (rows == null || rows.Count == 0)
                    return (false, "At least one row is required.");

                foreach (var row in rows)
                {
                    row.Unit = row.Unit?.Trim() ?? string.Empty;
                    if (row.Unit.Length > 0 && row.Unit == "Baht")
                        row.Color ??= "baht";
                }

                var invalidUnit = rows.FirstOrDefault(r => r.Unit.Length > 0 && !BudgetItemUnitOptions.Contains(r.Unit));
                if (invalidUnit != null)
                    return (false, $"'{invalidUnit.Unit}' is not a recognized unit.");

                var item = await _s1context.MasBudgetItem
                    .FirstOrDefaultAsync(i => i.budget_item_id == itemId);

                if (item == null)
                    return (false, "Item not found.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                var normalizedRows = await _s1context.MasBudgetItemRow
                    .Where(r => r.budget_item_id == itemId)
                    .OrderBy(r => r.budget_item_row_order)
                    .ThenBy(r => r.budget_item_row_id)
                    .ToListAsync();

                for (var index = 0; index < rows.Count; index++)
                {
                    var input = rows[index];
                    MasBudgetItemRowModel? normalizedRow;

                    if (input.RowId is int rowId)
                    {
                        normalizedRow = normalizedRows.FirstOrDefault(r => r.budget_item_row_id == rowId);
                        if (normalizedRow == null)
                            return (false, "One or more rows no longer match the current item layout. Reload and try again.");
                    }
                    else
                    {
                        normalizedRow = new MasBudgetItemRowModel
                        {
                            budget_item_id = itemId,
                            budget_item_row_order = index + 1,
                            created_by = modifierName,
                            created_date = now
                        };
                        _s1context.MasBudgetItemRow.Add(normalizedRow);
                        normalizedRows.Add(normalizedRow);
                    }

                    normalizedRow.budget_item_row_order = index + 1;
                    normalizedRow.budget_item_row_r = input.R
                        ?? normalizedRow.budget_item_row_r
                        ?? (itemId * 100 + index);
                    normalizedRow.budget_item_unit = input.Unit;
                    normalizedRow.budget_item_kind = string.IsNullOrWhiteSpace(input.Kind) ? "data" : input.Kind;
                    normalizedRow.budget_item_color = input.Color;
                    normalizedRow.budget_item_indent = input.Indent;

                    var isPricePerPcs = string.Equals(
                        input.Unit?.Trim(),
                        "Price/Pcs",
                        StringComparison.OrdinalIgnoreCase);
                    normalizedRow.budget_item_iscalculated = isPricePerPcs;
                    normalizedRow.calculation_key = isPricePerPcs
                        ? "BAHT_DIV_PCS"
                        : null;

                    normalizedRow.budget_item_row_isactive = true;
                    normalizedRow.modified_by = modifierName;
                    normalizedRow.modified_date = now;
                }

                foreach (var normalizedRow in normalizedRows.Where(r => r.budget_item_row_order > rows.Count))
                {
                    normalizedRow.budget_item_row_isactive = false;
                    normalizedRow.modified_by = modifierName;
                    normalizedRow.modified_date = now;
                }

                item.modified_by = modifierName;
                item.modified_date = now;

                await _s1context.SaveChangesAsync();

                return (true, "Units updated successfully.");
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
