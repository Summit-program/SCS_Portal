using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class UpdateBudgetItemRowMappingRequest
    {
        public int RowId { get; set; }
        public string MappingType { get; set; } = string.Empty;
        public List<string> MappingCodes { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        // Replaces a row's entire mapping set atomically (delete + reinsert, matching
        // MasBudgetItemRowMappingModel's own created-only design — a mapping change is never an
        // in-place edit). The table is the source of truth for every source type; this endpoint
        // deliberately permits Accounting to maintain GL mappings only.
        public async Task<(bool success, string message)>
            UpdateBudgetItemRowMappingAsync(
                UpdateBudgetItemRowMappingRequest request,
                string employeeId)
        {
            try
            {
                // Accounting maintains business-facing GL mappings only. Every other Odoo
                // source has query-specific semantics and is configured by development.
                var isGlMapping = request.MappingType == PdPlanActualSourceType.ExpenseGlGroup ||
                    request.MappingType == PdPlanActualSourceType.ExpenseGlAccountCode;
                if (!isGlMapping)
                    return (false, "Only GL Code or GL Group mappings can be changed here.");

                var row = await _s1context.MasBudgetItemRow
                    .FirstOrDefaultAsync(r => r.budget_item_row_id == request.RowId);
                if (row == null)
                    return (false, "Row not found.");

                var codes = (request.MappingCodes ?? new List<string>())
                    .Select(c => c?.Trim())
                    .Where(c => !string.IsNullOrEmpty(c))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                using var transaction = await _s1context.Database.BeginTransactionAsync();

                var existing = await _s1context.MasBudgetItemRowMapping
                    .Where(m => m.budget_item_row_id == request.RowId)
                    .ToListAsync();
                _s1context.MasBudgetItemRowMapping.RemoveRange(existing);

                foreach (var code in codes)
                {
                    _s1context.MasBudgetItemRowMapping.Add(new MasBudgetItemRowMappingModel
                    {
                        budget_item_row_id = request.RowId,
                        mapping_type = request.MappingType,
                        mapping_code = code!,
                        created_by = modifierName,
                        created_date = now
                    });
                }

                row.actual_source_type = codes.Count > 0 ? request.MappingType : null;
                row.modified_by = modifierName;
                row.modified_date = now;

                await _s1context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, codes.Count > 0
                    ? $"Mapping updated ({codes.Count} code{(codes.Count > 1 ? "s" : "")})."
                    : "Mapping cleared.");
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("UX_MasBudgetItemRowMapping_AccountCode_Unique") == true)
            {
                return (false, "One or more account codes are already mapped to a different item.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
