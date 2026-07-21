-- Category 6 (Stock Tool) roll-forward blocks (6.1/6.2/6.4) each go Beginning -> Add -> Less ->
-- Ending, whose label rows all sit at indent=1 (their muted Baht sibling gets +1 in the renderer
-- so both columns line up, see PDPlan.cshtml render.dataRow's `pad` calc). "Import expenses" is
-- another line inside that same roll-forward (summed into Ending alongside Add/Less — see
-- util.deriveSection6), but it's Baht-only (no Pcs equivalent) and was left at indent=0, so its
-- label rendered less indented than Beginning/Add/Less/Ending above and below it.
-- Safe to re-run: every statement sets an absolute value via JSON_MODIFY, none are conditional inserts.

UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 103; -- 6.1 Import expenses, r=174

UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 1016; -- 6.2 Import expenses, r=187

UPDATE MasBudgetItem
    SET budget_item_rows = JSON_MODIFY(budget_item_rows, '$[0].indent', 1),
        modified_by = SYSTEM_USER, modified_date = GETDATE()
    WHERE budget_item_id = 112; -- 6.4 Import expenses (รวมกับ PN), r=211
