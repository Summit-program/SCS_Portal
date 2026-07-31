/*
    RESTORE SNAPSHOT, not a migration. Captured 2026-07-31, immediately before
    odoo_mapping_code was dropped from dbo.MasBudgetItemRow (see
    2026-07-31_odoo_mapping_code_drop.sql / MAPPING log Step 33/34).

    Reconstructs every row's odoo_mapping_code value exactly as it stood at capture time.
    If the column has already been dropped, uncomment the ALTER TABLE below to add it back
    first (as NVARCHAR(MAX) NULL, matching its final live shape per Step 11) before running
    the UPDATEs.

    This is the ONLY durable copy of this data outside of a full DB backup -- by design,
    nothing in the running application reads or writes this column after 2026-07-31 (see
    Step 20/31: MasBudgetItemRowMapping is the sole source of truth for all 4 mapping types
    as of Step 31/32).
*/

-- Uncomment if the column no longer exists:
-- ALTER TABLE dbo.MasBudgetItemRow ADD odoo_mapping_code NVARCHAR(MAX) NULL;

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'[PT-%' WHERE budget_item_row_id = 1;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'[PT-%' WHERE budget_item_row_id = 2;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'[FG-%' WHERE budget_item_row_id = 5;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'[FG-%' WHERE budget_item_row_id = 6;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'TP_OK_QTY' WHERE budget_item_row_id = 31;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'TP_NG_QTY' WHERE budget_item_row_id = 33;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'CT_OK_QTY' WHERE budget_item_row_id = 35;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'CT_NG_QTY' WHERE budget_item_row_id = 37;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'6. COGS - Direct labor (Wages +Welfare)' WHERE budget_item_row_id = 124;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'7. COGS - Direct labor OT' WHERE budget_item_row_id = 125;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'8. COGS - Indirect labor (Wages +Welfare)' WHERE budget_item_row_id = 126;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'9. COGS - Indirect labor OT' WHERE budget_item_row_id = 127;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'10. COGS - Bonus|11. COGS - Employee benefit obligation' WHERE budget_item_row_id = 128;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'64100' WHERE budget_item_row_id = 129;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'64101|64102|64103|64104|64105|64106' WHERE budget_item_row_id = 130;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'12. COGS - Depreciation' WHERE budget_item_row_id = 131;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'70100|70102|70200|70202|70300|70302|70400|70500|71300|76102' WHERE budget_item_row_id = 134;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'70101|70201|70301' WHERE budget_item_row_id = 135;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'72300' WHERE budget_item_row_id = 136;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'71100|71301|71400' WHERE budget_item_row_id = 168;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'73001|73002|73003|73004|73005|73006|73100' WHERE budget_item_row_id = 169;
UPDATE dbo.MasBudgetItemRow SET odoo_mapping_code = N'71200|71201|71202|71203|71204|71205|76104|71101|71102|71103|74400|74401|74300|74301|74302|74303|72200|72201|74200|72100|72101|72102|72103|75300|75301|75302|75303|75100|75101|75200|74600|74100|74700|75400|75401|74900|77100|74500|74800|76111|76112|78103|78105|78107|78101|76100|76103|76105|76107|76108|76109|76113|77201|78100|78104|78106' WHERE budget_item_row_id = 170;

COMMIT TRANSACTION;
