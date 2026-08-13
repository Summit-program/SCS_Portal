using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public class DeleteBudgetItemRequest
    {
        public int ItemId { get; set; }
    }

    public partial class PdPlanService
    {
        // Hard delete — the item's budget_item_rows (sub-rows) and spacer config go with it
        // for free, since they live in the same row, not a separate table.
        public async Task<(bool success, string message)>
            DeleteBudgetItemAsync(
                int itemId,
                string employeeId)
        {
            try
            {
                var item = await _s1context.MasBudgetItem
                    .FirstOrDefaultAsync(i => i.budget_item_id == itemId);

                if (item == null)
                    return (false, "Item not found.");

                // "Set Weeks" (Accounting's date-range dialog) auto-creates a TrnBudgetMonth +
                // TrnBudgetWeek row for every active item just to hold the date range — even one
                // nobody has ever entered a Plan into. So checking "does any row exist" alone
                // (as this used to) blocked deleting items that only ever had that placeholder,
                // never real data. Only block when a row actually carries a saved figure: a
                // Before-Revised plan, or a current-Plan Version row (Month or Week).
                var monthRows = await _s1context.TrnBudgetMonth
                    .Where(m => m.budget_item_id == itemId)
                    .ToListAsync();
                var monthIds = monthRows.Select(m => m.budget_month_id).ToList();

                var weekRows = monthIds.Count > 0
                    ? await _s1context.TrnBudgetWeek.Where(w => monthIds.Contains(w.budget_month_id)).ToListAsync()
                    : new List<TrnBudgetWeekModel>();
                var weekIds = weekRows.Select(w => w.budget_week_id).ToList();

                var hasSavedPlan =
                    monthRows.Any(m => m.budget_month_plan != null)
                    || weekRows.Any(w => w.budget_week_plan != null)
                    || (monthIds.Count > 0 && await _s1context.TrnBudgetMonthVersion.AnyAsync(v => monthIds.Contains(v.budget_month_id)))
                    || (weekIds.Count > 0 && await _s1context.TrnBudgetWeekVersion.AnyAsync(v => weekIds.Contains(v.budget_week_id)));

                if (hasSavedPlan)
                    return (false, "This item already has saved Plan data and can't be deleted — use the Active checkbox in Edit Categories to hide it instead.");

                var editDepartmentMappings = await _s1context.MasBudgetItemEditDept
                    .Where(m => m.budget_item_id == itemId)
                    .ToListAsync();

                var normalizedRows = await _s1context.MasBudgetItemRow
                    .Where(r => r.budget_item_id == itemId)
                    .ToListAsync();
                var normalizedRowIds = normalizedRows.Select(r => r.budget_item_row_id).ToList();

                var rowMappings = normalizedRowIds.Count > 0
                    ? await _s1context.MasBudgetItemRowMapping
                        .Where(m => normalizedRowIds.Contains(m.budget_item_row_id))
                        .ToListAsync()
                    : new List<MasBudgetItemRowMappingModel>();

                await using var transaction = await _s1context.Database.BeginTransactionAsync();

                // No real Plan data — only empty date-range placeholders (if any) — so they can
                // safely go with the item instead of leaving them orphaned against a dropped FK.
                // TrnBudgetMonth/TrnBudgetWeek have no navigation property back to
                // MasBudgetItem (plain int FK column only, enforced purely at the DB level), so
                // EF has no relationship graph to order these deletes by — batching them into one
                // SaveChangesAsync alongside the item risked sending the item's DELETE first and
                // hitting the very FK this is trying to avoid. Committing the children first in
                // their own round-trip guarantees the DB sees them gone before the item's DELETE.
                if (weekRows.Count > 0) _s1context.TrnBudgetWeek.RemoveRange(weekRows);
                if (monthRows.Count > 0) _s1context.TrnBudgetMonth.RemoveRange(monthRows);
                if (editDepartmentMappings.Count > 0) _s1context.MasBudgetItemEditDept.RemoveRange(editDepartmentMappings);
                if (rowMappings.Count > 0) _s1context.MasBudgetItemRowMapping.RemoveRange(rowMappings);
                if (normalizedRows.Count > 0) _s1context.MasBudgetItemRow.RemoveRange(normalizedRows);
                if (weekRows.Count > 0 || monthRows.Count > 0 || normalizedRows.Count > 0 || editDepartmentMappings.Count > 0 || rowMappings.Count > 0)
                    await _s1context.SaveChangesAsync();

                _s1context.MasBudgetItem.Remove(item);
                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, "Item deleted successfully.");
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
