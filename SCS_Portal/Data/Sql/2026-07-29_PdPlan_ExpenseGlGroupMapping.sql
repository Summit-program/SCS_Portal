/*
    Map confirmed Category 5.2 PDPlan Baht rows to the existing Expense Summary GL groups.

    GetPdPlan.cs reads these values from GetGlGroupSummaryAsync(), which already sums
    TrnExpense by GL group. This script only configures the source mapping; it does not
    pull Odoo directly and it does not change saved Plan or Actual transactions.

    Multiple groups use | as the separator. Bonus therefore combines groups 10 and 11.
    Oil lubricant, Machine Part, and Other Expenses are intentionally excluded because
    they use account-code lists and need a separate account-level summary path.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET
        r.actual_source_type = N'ExpenseGlGroup',
        r.odoo_mapping_code = CASE LTRIM(RTRIM(i.budget_item_name))
            WHEN N'Direct labor'
                THEN N'6. COGS - Direct labor (Wages +Welfare)'
            WHEN N'Direct labor-OT'
                THEN N'7. COGS - Direct OT'
            WHEN N'Indirect labor'
                THEN N'8. COGS - Indirect labor (Wages +Welfare)'
            WHEN N'Indirect labor-OT'
                THEN N'9. COGS - Indirect labor OT'
            WHEN N'Bonus &Employee benefit obligation'
                THEN N'10. COGS - Bonus|11.COGS - Bonus'
            WHEN N'Depreciation'
                THEN N'12. COGS - Depreciation'
        END,
        r.modified_by = SYSTEM_USER,
        r.modified_date = GETDATE()
    FROM dbo.MasBudgetItemRow r
    INNER JOIN dbo.MasBudgetItem i
        ON i.budget_item_id = r.budget_item_id
    WHERE i.budget_category_id = 5
      AND i.budget_item_isactive = 1
      AND r.budget_item_row_isactive = 1
      AND r.budget_item_iscalculated = 0
      AND r.budget_item_unit = N'Baht'
      AND LTRIM(RTRIM(i.budget_item_name)) IN
      (
          N'Direct labor',
          N'Direct labor-OT',
          N'Indirect labor',
          N'Indirect labor-OT',
          N'Bonus &Employee benefit obligation',
          N'Depreciation'
      );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;

    DECLARE @errorMessage NVARCHAR(2048) = ERROR_MESSAGE();
    RAISERROR('%s', 16, 1, @errorMessage);
END CATCH;

SELECT
    c.budget_category_name,
    i.budget_item_id,
    i.budget_item_name,
    r.budget_item_row_id,
    r.budget_item_row_r,
    r.budget_item_unit,
    r.actual_source_type,
    r.odoo_mapping_code,
    r.budget_item_iscalculated,
    r.budget_item_row_isactive
FROM dbo.MasBudgetItemRow r
INNER JOIN dbo.MasBudgetItem i
    ON i.budget_item_id = r.budget_item_id
INNER JOIN dbo.MasBudgetCategory c
    ON c.budget_category_id = i.budget_category_id
WHERE i.budget_category_id = 5
  AND LTRIM(RTRIM(i.budget_item_name)) IN
  (
      N'Direct labor',
      N'Direct labor-OT',
      N'Indirect labor',
      N'Indirect labor-OT',
      N'Bonus &Employee benefit obligation',
      N'Depreciation'
  )
ORDER BY i.budget_item_displayorder, r.budget_item_row_order, r.budget_item_row_id;
