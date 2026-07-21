-- PD Plan worksheet adjustments (Category 4 — Materials), requested for the Sale & PD Plan page.
-- Safe to re-run: every statement sets an absolute value, none are conditional inserts.

-- Fold "Add: Purchase in Month" + "PD" into a single row (item 30 keeps its Kgs values,
-- item 31 "PD" is retired via Active/Inactive — GetPdPlan.cs already drops rows whose
-- owning item is inactive, so no code change is needed to hide it).
UPDATE MasBudgetItem SET budget_item_name = N'Add: Purchase in Month PD', modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 30;
UPDATE MasBudgetItem SET budget_item_isactive = 0, modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 31;

-- Fold the second "Add: Purchase in Month" + "Engineer" into a single row the same way.
UPDATE MasBudgetItem SET budget_item_name = N'Add: Purchase in Month Engineer', modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 1002;
UPDATE MasBudgetItem SET budget_item_isactive = 0, modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 32;

-- Swap WIP Dead stock /VAVE/Other ahead of the "no FCST" row (worksheet row order itself is
-- hardcoded in GetPdPlan.cs; this keeps the Edit Categories item list in the same order).
UPDATE MasBudgetItem SET budget_item_displayorder = 32, modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 61; -- WIP Dead stock /VAVE/Other
UPDATE MasBudgetItem SET budget_item_displayorder = 33, modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 60; -- WIP รุ่นงานที่ไม่ได้มี FCST ขายในเดือน

-- Same swap for the FG pair.
UPDATE MasBudgetItem SET budget_item_displayorder = 38, modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 67; -- FG Dead stock /VAVE/Other
UPDATE MasBudgetItem SET budget_item_displayorder = 39, modified_by = SYSTEM_USER, modified_date = GETDATE() WHERE budget_item_id = 66; -- FG รุ่นงานที่ไม่ได้มี FCST ขายในเดือน
