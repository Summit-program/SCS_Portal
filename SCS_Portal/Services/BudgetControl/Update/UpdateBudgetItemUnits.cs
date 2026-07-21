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

                item.budget_item_rows = SerializeBudgetItemRows(rows);
                item.modified_by = modifierName;
                item.modified_date = DateTimeHelper.NowUnspecified;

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
