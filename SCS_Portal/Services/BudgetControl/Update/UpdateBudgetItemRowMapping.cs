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
        // in-place edit). This table is the sole source of truth for all 4 mapping types as of
        // 2026-07-31 — the legacy odoo_mapping_code column it replaced has been dropped (see
        // 2026-07-31_odoo_mapping_code_drop.sql / 2026-07-31_odoo_mapping_code_restore_snapshot.sql).
        public async Task<(bool success, string message)>
            UpdateBudgetItemRowMappingAsync(
                UpdateBudgetItemRowMappingRequest request,
                string employeeId)
        {
            try
            {
                var isSingleValueType = request.MappingType == PdPlanActualSourceType.OdooInvoiceLineNamePrefix ||
                    request.MappingType == PdPlanActualSourceType.OdooMrpProduction ||
                    request.MappingType == PdPlanActualSourceType.OdooStockValuationLayer ||
                    request.MappingType == PdPlanActualSourceType.OdooImportChargeFg ||
                    request.MappingType == PdPlanActualSourceType.OdooStockValuationBeginningBalance ||
                    request.MappingType == PdPlanActualSourceType.OdooStockValuationProductCode ||
                    request.MappingType == PdPlanActualSourceType.OdooMrpRawMaterial;
                if (!isSingleValueType &&
                    request.MappingType != PdPlanActualSourceType.ExpenseGlGroup &&
                    request.MappingType != PdPlanActualSourceType.ExpenseGlAccountCode)
                    return (false, $"'{request.MappingType}' is not a mappable source type.");

                var row = await _s1context.MasBudgetItemRow
                    .FirstOrDefaultAsync(r => r.budget_item_row_id == request.RowId);
                if (row == null)
                    return (false, "Row not found.");

                var codes = (request.MappingCodes ?? new List<string>())
                    .Select(c => c?.Trim())
                    .Where(c => !string.IsNullOrEmpty(c))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // OdooInvoiceLineNamePrefix/OdooMrpProduction/OdooMrpRawMaterial are always
                // single-value — never a pipe list, unlike GL group/account code (see
                // SyncPdPlanActual.cs's ActualKey, which assumes exactly one code per row).
                if (isSingleValueType && codes.Count > 1)
                    return (false, $"'{request.MappingType}' rows can only have one mapping code.");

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
