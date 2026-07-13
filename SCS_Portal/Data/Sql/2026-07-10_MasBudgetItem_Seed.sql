-- Seed MasBudgetItem with the distinct sub-item names currently hardcoded in GetPdPlan.cs
-- Dedup scope: unique within each budget_category_id (matches how the worksheet reuses the same
-- item name across repeated sub-blocks, e.g. Section 6's 4 tooling blocks).
-- Safe to re-run: skips rows that already exist for the same (category, name).

-- Category 1
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 1 AND budget_item_name = N'-Trading part')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (1, N'-Trading part', 1, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 1 AND budget_item_name = N'-SCS Part')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (1, N'-SCS Part', 2, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 1 AND budget_item_name = N'Total')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (1, N'Total', 3, 1, SYSTEM_USER, GETDATE());

-- Category 2
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 2 AND budget_item_name = N'Purchase FG')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (2, N'Purchase FG', 1, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 2 AND budget_item_name = N'Import expenses')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (2, N'Import expenses', 2, 1, SYSTEM_USER, GETDATE());

-- Category 3
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.1 PD-Plan (FM)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.1 PD-Plan (FM)', 1, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'PD output (Good+NG)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'PD output (Good+NG)', 2, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Setup')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Setup', 3, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Total used (Good+Setup)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Total used (Good+Setup)', 4, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG FM')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG FM', 5, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.2 PD-Plan (EN)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.2 PD-Plan (EN)', 6, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG EN')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG EN', 7, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.3 PD-Plan (TP)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.3 PD-Plan (TP)', 8, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG TP')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG TP', 9, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.4 PD-Plan (CT)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.4 PD-Plan (CT)', 10, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG CT')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG CT', 11, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.5 PD-Plan (FI)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.5 PD-Plan (FI)', 12, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG FI')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG FI', 13, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.6 Plan Rework (งาน NG รอบสุดท้าย & งานล้างคราบดำ FI)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.6 Plan Rework (งาน NG รอบสุดท้าย & งานล้างคราบดำ FI)', 14, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG Rework')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG Rework', 15, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'3.7 Plan งาน Hold (ติดปัญหาคุณภาพ)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'3.7 Plan งาน Hold (ติดปัญหาคุณภาพ)', 16, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'NG')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'NG', 17, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Total NG (FM &TP&FI &Other)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Total NG (FM &TP&FI &Other)', 18, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Less: Stock variance (By PD STD)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Less: Stock variance (By PD STD)', 19, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Less: Stock out other')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Less: Stock out other', 20, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Net Output')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Net Output', 21, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'Total')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'Total', 22, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 3 AND budget_item_name = N'% Per cost mat /Selling price')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (3, N'% Per cost mat /Selling price', 23, 1, SYSTEM_USER, GETDATE());

-- Category 4
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-Beginning raw material')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-Beginning raw material', 1, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-Add: Purchase in Month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-Add: Purchase in Month', 2, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'PD')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'PD', 3, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Engineer')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Engineer', 4, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-Less: Used in Month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-Less: Used in Month', 5, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-Add/Less: Stock adj')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-Add/Less: Stock adj', 6, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-Ending materials')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-Ending materials', 7, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'% Stock Materials per sale')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'% Stock Materials per sale', 8, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Detail Stock RM')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Detail Stock RM', 9, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Location Store')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Location Store', 10, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'STD Stock=25 % of  PD FC next month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'STD Stock=25 % of  PD FC next month', 11, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Location FM/TP')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Location FM/TP', 12, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'STD Stock=15 % of  PD FC next month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'STD Stock=15 % of  PD FC next month', 13, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'VAVE/Dead stock')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'VAVE/Dead stock', 14, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Total')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Total', 15, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'STD Stock=40 % of  PD FC next month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'STD Stock=40 % of  PD FC next month', 16, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'New STD Stock=30 % (WH=20% PD=7% Other 3%) of  PD FC next month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'New STD Stock=30 % (WH=20% PD=7% Other 3%) of  PD FC next month', 17, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Inventory WIP/FG')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Inventory WIP/FG', 18, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Stock Beginning (ERP)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Stock Beginning (ERP)', 19, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Add : Purchase FG')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Add : Purchase FG', 20, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Add : PD output')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Add : PD output', 21, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Total Inventory for sale')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Total Inventory for sale', 22, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Less : Sale in month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Less : Sale in month', 23, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Less : Adj.Stock')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Less : Adj.Stock', 24, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Ending Inventory (ERP)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Ending Inventory (ERP)', 25, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'% Ending Inventory /Sale Plan (Qty)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'% Ending Inventory /Sale Plan (Qty)', 26, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Stock Count')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Stock Count', 27, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Stock Diff')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Stock Diff', 28, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Detail Stock ending (Stock count)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Detail Stock ending (Stock count)', 29, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-WIP Hold งานปัญหาคุณภาพ (FI&TP&WH Recheck)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-WIP Hold งานปัญหาคุณภาพ (FI&TP&WH Recheck)', 30, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-WIP Hold งานรอล้างคราบดำ FI')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-WIP Hold งานรอล้างคราบดำ FI', 31, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-WIP รุ่นงานที่ไม่ได้มี FCST ขายในเดือน')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-WIP รุ่นงานที่ไม่ได้มี FCST ขายในเดือน', 32, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-WIP Dead stock /VAVE/Other')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-WIP Dead stock /VAVE/Other', 33, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-WIP งาน PT (Part Trading)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-WIP งาน PT (Part Trading)', 34, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'-WIP (STD=Min 13%, Mid 15%, Max 25%)' + CHAR(10) + N'*เดิม STD 20%*')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'-WIP (STD=Min 13%, Mid 15%, Max 25%)' + CHAR(10) + N'*เดิม STD 20%*', 35, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Total WIP')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Total WIP', 36, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'- FG Hold งาน NG รอตรวจสอบ (QCL&WH)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'- FG Hold งาน NG รอตรวจสอบ (QCL&WH)', 37, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'- FG รุ่นงานที่ไม่ได้มี FCST ขายในเดือน')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'- FG รุ่นงานที่ไม่ได้มี FCST ขายในเดือน', 38, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'- FG Dead stock /VAVE/Other')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'- FG Dead stock /VAVE/Other', 39, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'- FG งาน PT (Part Trading)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'- FG งาน PT (Part Trading)', 40, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'- FG (STD=Min 37%, Mid 44%, Max 74%)' + CHAR(10) + N'*เดิม STD 40%*')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'- FG (STD=Min 37%, Mid 44%, Max 74%)' + CHAR(10) + N'*เดิม STD 40%*', 41, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Total FG')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Total FG', 42, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 4 AND budget_item_name = N'Total WIP & FG')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (4, N'Total WIP & FG', 43, 1, SYSTEM_USER, GETDATE());

-- Category 5
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'5.1 Tool /Plate / Packing /Trial &Modify')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'5.1 Tool /Plate / Packing /Trial &Modify', 1, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Tool FM#3,4,5 (Tool life)' + CHAR(10) + N'เริ่ม คำนวณต้นทุนตาม Tool life 08/06/26')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Tool FM#3,4,5 (Tool life)' + CHAR(10) + N'เริ่ม คำนวณต้นทุนตาม Tool life 08/06/26', 2, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Tool used PD - Adjustment')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Tool used PD - Adjustment', 3, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Tool Supply/Tool Accessory')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Tool Supply/Tool Accessory', 4, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Trial expenses')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Trial expenses', 5, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Modify Tool')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Modify Tool', 6, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Modify Tool (New model)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Modify Tool (New model)', 7, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Plate service')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Plate service', 8, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Packing  expenses (DL+FI)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Packing  expenses (DL+FI)', 9, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Total')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Total', 10, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Cost/Output')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Cost/Output', 11, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'% Per sale (Price/Unit)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'% Per sale (Price/Unit)', 12, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'5.2 Labor & Other expenses')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'5.2 Labor & Other expenses', 13, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Direct labor')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Direct labor', 14, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Direct labor-OT')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Direct labor-OT', 15, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Indirect labor')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Indirect labor', 16, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Indirect labor-OT')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Indirect labor-OT', 17, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Bonus &Employee benefit obligation')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Bonus &Employee benefit obligation', 18, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Oil lubricant')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Oil lubricant', 19, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Machine Part /Repair & maintenance')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Machine Part /Repair & maintenance', 20, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Depreciation')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Depreciation', 21, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Other expenses')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Other expenses', 22, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'5.3 Sale & Admin expenses')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'5.3 Sale & Admin expenses', 23, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Salary & Welfare')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Salary & Welfare', 24, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'OT')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'OT', 25, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'Transportation goods')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'Transportation goods', 26, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 5 AND budget_item_name = N'% Per sale')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (5, N'% Per sale', 27, 1, SYSTEM_USER, GETDATE());

-- Category 6
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'6.1 Tooling - Tool FM#3,4,5 (Tool life) # Planing')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'6.1 Tooling - Tool FM#3,4,5 (Tool life) # Planing', 1, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Beginning  Tool')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Beginning  Tool', 2, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'Received Tool from Eng')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'Received Tool from Eng', 3, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Add: Purchase in Month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Add: Purchase in Month', 4, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'Import expenses')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'Import expenses', 5, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Less: Used in Month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Less: Used in Month', 6, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Ending Tool Before dead stock')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Ending Tool Before dead stock', 7, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'6.2 Tooling - Tool Supply # Planing')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'6.2 Tooling - Tool Supply # Planing', 8, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'6.3 Tool Stop model & Bom revision-Can''t modify')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'6.3 Tool Stop model & Bom revision-Can''t modify', 9, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Add: Purchase/Modify in Month')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Add: Purchase/Modify in Month', 10, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Ending Tool  dead stock')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Ending Tool  dead stock', 11, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'6.4 Tooling Stock # Engineer')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'6.4 Tooling Stock # Engineer', 12, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'Transfer tool trial to tool control')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'Transfer tool trial to tool control', 13, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'Import expenses (รวมกับ PN)')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'Import expenses (รวมกับ PN)', 14, 1, SYSTEM_USER, GETDATE());
IF NOT EXISTS (SELECT 1 FROM MasBudgetItem WHERE budget_category_id = 6 AND budget_item_name = N'-Ending Tool')
    INSERT INTO MasBudgetItem (budget_category_id, budget_item_name, budget_item_displayorder, budget_item_isactive, created_by, created_date)
    VALUES (6, N'-Ending Tool', 15, 1, SYSTEM_USER, GETDATE());

