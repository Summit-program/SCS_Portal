/*
    Stores an authorized user's correction separately from the Odoo-synced
    budget_week_actual value. NULL means display the Odoo value.
*/
SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.TrnBudgetWeek', N'budget_week_actual_override') IS NULL
BEGIN
    ALTER TABLE dbo.TrnBudgetWeek
        ADD budget_week_actual_override DECIMAL(18, 2) NULL;
END;

SELECT COLUMN_NAME, DATA_TYPE, NUMERIC_PRECISION, NUMERIC_SCALE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = N'dbo'
  AND TABLE_NAME = N'TrnBudgetWeek'
  AND COLUMN_NAME = N'budget_week_actual_override';
