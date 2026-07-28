/*
    Map confirmed Category 5.2 account-code PDPlan rows to existing Expense Summary rows.

    This does not pull Odoo directly and does not modify TrnExpense. GetPdPlan.cs sums
    the matching account-code rows from GetExpensesTableAsync(). Other Expenses is
    intentionally excluded for now because its list overlaps these accounts.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET
        r.actual_source_type = N'ExpenseGlAccountCode',
        r.odoo_mapping_code = CASE LTRIM(RTRIM(i.budget_item_name))
            WHEN N'Oil lubricant'
                THEN N'64100'
            WHEN N'Machine Part /Repair & maintenance'
                THEN N'64101|64102|64103|64104|64105|64106|64107'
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
          N'Oil lubricant',
          N'Machine Part /Repair & maintenance'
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
      N'Oil lubricant',
      N'Machine Part /Repair & maintenance'
  )
ORDER BY i.budget_item_displayorder, r.budget_item_row_order, r.budget_item_row_id;
