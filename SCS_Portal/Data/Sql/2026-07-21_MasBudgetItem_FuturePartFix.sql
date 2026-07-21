-- "Future Part" (item id=4004, Category 1 · Sale Forecast) was created through the plain
-- "add item" flow (CreateBudgetItemAsync), which only inserts the MasBudgetItem row and leaves
-- budget_item_rows NULL — GetPdPlan.cs then falls back to a single generic indent=0/unit=""
-- row, and the item landed after "Total" in display order (CreateBudgetItemAsync always
-- appends at MAX(displayorder)+1). Both need fixing:
--  1. Give it the same 3-row Pcs(indent=1)/Baht(indent=0)/Price-Pcs(indent=0) shape as its
--     siblings "Trading part"/"SCS Part", with fresh R values (216-218; 215 was the highest R
--     used anywhere in the workbook before this).
--  2. Move it back above "Total" (Total's own math reads the sale-forecast rows above it as
--     its components — see util.section1Triplets in PDPlan.cshtml — so a data row sitting
--     after Total gets treated as if it were the grand total instead of a real total).
-- Safe to re-run: every statement sets an absolute value, none are conditional inserts.

UPDATE MasBudgetItem
    SET budget_item_rows = N'[{"unit":"Pcs","kind":"data","color":null,"indent":1,"r":216},{"unit":"Baht","kind":"data","color":"baht","indent":0,"r":217},{"unit":"Price/Pcs","kind":"data","color":null,"indent":0,"r":218}]',
        budget_item_displayorder = 3,
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 4004; -- Future Part

UPDATE MasBudgetItem
    SET budget_item_displayorder = 4,
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 3 AND budget_category_id = 1; -- Total, pushed back below Future Part
