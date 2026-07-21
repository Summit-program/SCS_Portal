-- Splits Plan storage from "1 value per item per month" to "1 value per worksheet row per
-- month" — items with multiple editable rows (e.g. a Pcs main row plus Baht/Price sub-rows)
-- were previously sharing a single TrnBudgetMonth row, so editing one row's Plan silently
-- overwrote every sibling row's Plan too. budget_item_row_r pins which worksheet row (R) a
-- given TrnBudgetMonth row belongs to; existing rows default to 0 (legacy "no specific row").
IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'TrnBudgetMonth' AND COLUMN_NAME = 'budget_item_row_r'
)
    ALTER TABLE TrnBudgetMonth ADD budget_item_row_r INT NOT NULL DEFAULT 0;
