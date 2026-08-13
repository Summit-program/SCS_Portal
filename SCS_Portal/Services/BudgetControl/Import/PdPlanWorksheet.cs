using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// Loads the budget worksheet — categories, items, rows and the GL wiring that goes with
        /// them — into a database that has never had one, from the baseline in
        /// PdPlanWorksheetDefaults. All-or-nothing: it runs only when the worksheet is completely
        /// empty, and does nothing at all otherwise.
        /// </summary>
        /// <remarks>
        /// The emptiness check is the whole safety story, and it is deliberately coarse. Filling in
        /// only the pieces that happen to be missing sounds friendlier but is wrong on a database
        /// anyone has edited: DeleteBudgetItemAsync removes rows outright, so a "missing" item is
        /// as likely to be one somebody deleted on purpose as one that never arrived — and putting
        /// it back, under its original id, would be a silent reversal of their decision. The same
        /// reasoning covers rows attaching themselves to an unrelated item that happens to hold the
        /// baseline's id.
        ///
        /// Why this exists: the worksheet used to arrive as SQL under SCS_Portal/Data/Sql, which
        /// .gitignore excludes, so a fresh clone produced an empty PD Plan — and an empty PD Plan
        /// also strands PdPlanActualSourceDefaults, whose addresses have no rows to bind to.
        ///
        /// Item ids are inserted verbatim under IDENTITY_INSERT so those addresses resolve. Safe
        /// precisely because the table was empty a moment earlier.
        ///
        /// Inactive categories, items, rows and edit-department assignments are reproduced as
        /// inactive. They are not noise: an inactive row is a line somebody retired, and bringing
        /// it back active would put it on the worksheet and, for an edit-department assignment,
        /// hand out access nobody granted.
        ///
        /// Only the GL wiring is written. The Odoo sources in PdPlanActualSourceDefaults stay in
        /// code and are resolved per sync, so a bootstrapped row pulls its Actual while still
        /// showing as unmapped in the mapping editor. Known and accepted: writing them would make
        /// this method a prerequisite for any figure at all, which is the safety net that
        /// in-memory resolution exists to provide.
        /// </remarks>
        public async Task<(bool success, string message)> BootstrapPdPlanWorksheetAsync(string employeeId)
        {
            if (await _s1context.MasBudgetItem.AnyAsync() ||
                await _s1context.MasBudgetCategory.AnyAsync() ||
                await _s1context.MasBudgetItemRow.AnyAsync() ||
                await _s1context.MasBudgetItemEditDept.AnyAsync())
            {
                return (true, "Worksheet already present — nothing to load.");
            }

            var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
            var now = DateTimeHelper.NowUnspecified;

            await using var transaction = await _s1context.Database.BeginTransactionAsync();

            foreach (var c in BudgetCategoryDefaults)
            {
                _s1context.MasBudgetCategory.Add(new MasBudgetCategoryModel
                {
                    budget_category_id = c.CategoryId,
                    budget_category_name = c.Name,
                    budget_category_displayorder = c.DisplayOrder,
                    budget_category_edit_dept_code = c.EditDeptCode,
                    budget_category_isactive = c.IsActive,
                    created_by = modifierName,
                    created_date = now
                });
            }
            await SaveWithIdentityInsertAsync(IdentityInsertTable.BudgetCategory);

            foreach (var i in BudgetItemDefaults)
            {
                _s1context.MasBudgetItem.Add(new MasBudgetItemModel
                {
                    budget_item_id = i.ItemId,
                    budget_category_id = i.CategoryId,
                    budget_item_name = i.Name,
                    budget_item_displayorder = i.DisplayOrder,
                    budget_item_spacer_after = i.SpacerAfter,
                    budget_item_isactive = i.IsActive,
                    created_by = modifierName,
                    created_date = now
                });
            }
            await SaveWithIdentityInsertAsync(IdentityInsertTable.BudgetItem);

            foreach (var r in BudgetItemRowDefaults)
            {
                _s1context.MasBudgetItemRow.Add(new MasBudgetItemRowModel
                {
                    budget_item_id = r.ItemId,
                    budget_item_row_r = r.RowR,
                    budget_item_row_order = r.RowOrder,
                    budget_item_unit = r.Unit,
                    budget_item_kind = r.Kind,
                    budget_item_color = r.Color,
                    budget_item_indent = r.Indent,
                    budget_item_iscalculated = r.IsCalculated,
                    calculation_key = r.CalculationKey,
                    budget_item_row_isactive = r.IsActive,
                    created_by = modifierName,
                    created_date = now
                });
            }
            await _s1context.SaveChangesAsync();

            foreach (var d in BudgetItemEditDeptDefaults)
            {
                _s1context.MasBudgetItemEditDept.Add(new MasBudgetItemEditDeptModel
                {
                    budget_item_id = d.ItemId,
                    budget_item_edit_dept_code = d.DeptCode,
                    budget_item_edit_dept_isactive = d.IsActive,
                    created_by = modifierName,
                    created_date = now
                });
            }
            await _s1context.SaveChangesAsync();

            // The mapping editor reads actual_source_type alongside the codes, so a row given codes
            // but no source type would render as unwired. Both are written here, onto rows this run
            // has just created.
            var rows = await _s1context.MasBudgetItemRow.ToListAsync();
            var glCodesWritten = 0;

            foreach (var gl in PdPlanGlMappingDefaults)
            {
                var row = FindWorksheetRow(rows, gl.ItemId, gl.RowR);
                if (row == null)
                    continue;

                row.actual_source_type = gl.SourceType;

                foreach (var code in gl.Codes)
                {
                    _s1context.MasBudgetItemRowMapping.Add(new MasBudgetItemRowMappingModel
                    {
                        budget_item_row_id = row.budget_item_row_id,
                        mapping_type = gl.SourceType,
                        mapping_code = code,
                        created_by = modifierName,
                        created_date = now
                    });
                    glCodesWritten++;
                }
            }
            await _s1context.SaveChangesAsync();

            await transaction.CommitAsync();

            return (true,
                $"Worksheet loaded: {BudgetCategoryDefaults.Length} categories, " +
                $"{BudgetItemDefaults.Length} items, {BudgetItemRowDefaults.Length} rows, " +
                $"{BudgetItemEditDeptDefaults.Length} edit-department assignment(s), " +
                $"{glCodesWritten} GL mapping code(s).");
        }

        /// <summary>
        /// The tables whose baseline ids are inserted verbatim. A closed set rather than a string
        /// parameter, because the name is interpolated into a raw SET IDENTITY_INSERT statement —
        /// which EF has no API for — and a table name arriving as free text there is the wrong
        /// shape whatever today's call sites happen to pass.
        /// </summary>
        private enum IdentityInsertTable
        {
            BudgetCategory,
            BudgetItem
        }

        private async Task SaveWithIdentityInsertAsync(IdentityInsertTable table)
        {
            var tableName = table switch
            {
                IdentityInsertTable.BudgetCategory => "MasBudgetCategory",
                IdentityInsertTable.BudgetItem => "MasBudgetItem",
                _ => throw new ArgumentOutOfRangeException(nameof(table))
            };

            await _s1context.Database.ExecuteSqlRawAsync($"SET IDENTITY_INSERT dbo.{tableName} ON");
            try
            {
                await _s1context.SaveChangesAsync();
            }
            finally
            {
                await _s1context.Database.ExecuteSqlRawAsync($"SET IDENTITY_INSERT dbo.{tableName} OFF");
            }
        }
    }
}
