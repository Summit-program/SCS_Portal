-- Adds a marker for the blank "spacer" rows that visually separate item groups on the PD Plan
-- worksheet. A spacer isn't owned by any item, so it can't live inside that item's
-- budget_item_rows JSON — this flag says "insert a blank row after this item's rows".
-- Backfilled for the legacy 202 hardcoded rows by the one-time migration routine; false/null
-- for new items unless the editor sets it explicitly.

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'MasBudgetItem') AND name = 'budget_item_spacer_after'
)
    ALTER TABLE MasBudgetItem ADD budget_item_spacer_after BIT NULL;
