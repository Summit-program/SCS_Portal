-- Category 5 (Factory expenses) is the only category whose data-line items sit at the same
-- indent (0) as their own section header ("5.1 Tool...", "5.2 Labor...", "5.3 Sale & Admin...").
-- Everywhere else on the sheet (e.g. Category 4's "Inventory WIP/FG" block, Category 6's
-- Beginning/Add/Less/Ending roll-forwards) a header's child line items sit one level deeper
-- (indent=1) than the header itself. Bumps 5.1/5.2/5.3's expense lines to match that convention.
-- Excludes each block's Total / Cost/Output / % Per sale rows (the bold, light-blue-highlighted
-- summary lines), which intentionally stay at indent=0.
-- Safe to re-run: every statement sets an absolute value via JSON_MODIFY, none are conditional inserts.

-- 5.1 Tool /Plate / Packing /Trial &Modify: Tool FM#3,4,5 .. Packing expenses (DL+FI)
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id IN (73, 74, 75, 76, 77, 78, 79, 80); -- r=125..132

-- 5.2 Labor & Other expenses: Direct labor .. Other expenses
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id IN (85, 86, 87, 88, 89, 90, 91, 92, 93); -- r=138..146

-- 5.3 Sale & Admin expenses: Salary & Welfare .. Other expenses
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id IN (95, 96, 1009, 97, 1010, 1011); -- r=156..161
