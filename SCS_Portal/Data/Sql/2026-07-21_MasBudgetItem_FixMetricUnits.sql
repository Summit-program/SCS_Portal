-- Fixes worksheet rows whose Unit was left blank (or wrongly copied as "Pcs") when they were
-- created, which made PDPlan.cshtml's U.fmt() render their computed ratio as a plain rounded
-- integer (e.g. "4") instead of a percentage/currency-per-unit — see PDPlan.cshtml util.fmt():
-- only isPct()/isPrice() units get %/Baht formatting, everything else falls back to
-- Math.round(v).toLocaleString().
-- Safe to re-run: every statement sets an absolute value via JSON_MODIFY, none are conditional inserts.

-- Category 4 (Materials) — "% Ending Inventory /Sale Plan (Qty)" was configured with unit "Pcs"
-- (copied from its Inventory-block siblings, which really are Pcs quantities); its own value is
-- Ending Inventory (ERP) ÷ Sale Forecast Total Pcs, a ratio that must render as a percentage.
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].unit', N'% Ending Inv/Sale Plan(Qty)'),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 54; -- % Ending Inventory /Sale Plan (Qty), r=102

-- Category 5 (Factory expenses) — the three repeating "Cost/Output" rows (Tool / Labor / grand
-- COGS blocks) were left with a blank unit; Cost/Output is Baht per output Pcs.
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].unit', N'Cost/Pcs'),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id IN (82, 1004, 1007); -- Cost/Output, r=134/148/152

-- Same for the three "% Per sale (Price/Unit)" rows that follow each Cost/Output.
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].unit', N'% Per sale (Price/Unit)'),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id IN (83, 1005, 1008); -- % Per sale (Price/Unit), r=135/149/153

-- 5.3 Sale & Admin expenses' own "% Per sale" (no Cost/Output row precedes this one — its ratio
-- is Total(R162) ÷ Sale Forecast Total Baht directly) has the same blank-unit problem.
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].unit', N'% Per sale (Price/Unit)'),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 98; -- % Per sale, r=163

-- Category 4 (Materials) — "% Stock Materials per sale" (Ending materials Baht ÷ Sale Forecast
-- Total Baht) has the same blank-unit problem; a full sweep of every active "metric"-kind row
-- confirmed this is the only other one still affected.
UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].unit', N'% Stock Materials per sale'),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 36; -- % Stock Materials per sale, r=80
