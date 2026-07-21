-- Same misalignment pattern as the Section 5/6 indent fixes: a multi-row item's label-carrying
-- row (its rows[0]) sits at indent=0 while its own blank-label sibling rows below it (rows[1+])
-- also sit at indent=0 — but PDPlan.cshtml's render.dataRow gives every blank-label ("muted") row
-- an automatic +1 indent bump, so the label ends up rendering shallower (pad 10px) than its own
-- Baht/%/second sub-row (pad 34px). The fix throughout this sheet is indent=1 on rows[0] so both
-- line up. For single-row items sitting directly under a "3.x ..." header this also nests them
-- one level under that header, matching every other header/child block on the sheet.
-- Safe to re-run: every statement sets an absolute value via JSON_MODIFY, none are conditional inserts.

-- Category 2 (Purchase FG)
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 4;  -- Purchase FG, r=17
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 5;  -- Import expenses, r=19

-- Category 3 (PD Plan) — Net Output / Total NG / NG (direct children of Section 3, no 3.x block)
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 26; -- Net Output, r=57
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 23; -- Total NG (FM &TP&FI &Other), r=53
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 22; -- NG (under 3.7 Plan ... Hold), r=51

-- 3.6 Plan Rework - NG Rework
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 20; -- NG Rework, r=48

-- 3.5 PD-Plan (FI) - NG FI
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 18; -- NG FI, r=45

-- 3.4 PD-Plan (CT) - NG CT
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 16; -- NG CT, r=42

-- 3.3 PD-Plan (TP) - NG TP
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 14; -- NG TP, r=39

-- 3.2 PD-Plan (EN) - NG EN
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 12; -- NG EN, r=35

-- 3.1 PD-Plan (FM) - PD output (Good+NG) .. NG FM
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 7;  -- PD output (Good+NG), r=26
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 8;  -- Setup, r=27
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 9;  -- Total used (Good+Setup), r=28
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 10; -- NG FM, r=30

-- Category 4 (Materials) — "PD" is the Baht half of "Add: Purchase in Month PD" (a separate
-- MasBudgetItem, not a sub-row of item 30), so it needs the same indent=1 to line up under it.
UPDATE MasBudgetItem SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1), modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 31; -- PD, r=70
