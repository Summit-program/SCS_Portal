-- Widens budget_item_spacer_after from a single BIT flag to a TINYINT count.
-- Needed because a legacy worksheet spacer is unconditional/positional in the old hardcoded
-- code (independent of any item's active state) — when every item between two such spacers is
-- Inactive and gets filtered out of the PD Plan render, both spacers must still surface as
-- blank rows, collapsed onto the nearest preceding *visible* item. A boolean can't hold "2
-- spacers accumulated here"; a count can. Existing 0/1 values widen losslessly.

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'MasBudgetItem') AND name = 'budget_item_spacer_after' AND system_type_id = TYPE_ID('bit')
)
    ALTER TABLE MasBudgetItem ALTER COLUMN budget_item_spacer_after TINYINT NULL;
