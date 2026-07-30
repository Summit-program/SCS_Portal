/*
    ONE-TIME. Drops MasBudgetItemRow.odoo_mapping_code -- the pipe-list column Phase B
    (2026-07-30/31) replaced with the MasBudgetItemRowMapping child table for all 4 mapping
    types (ExpenseGlGroup, ExpenseGlAccountCode, OdooInvoiceLineNamePrefix, OdooMrpProduction).

    PREREQUISITE, already done as of 2026-07-31:
      - MasBudgetItemRowMapping backfilled for all 4 types (2026-07-30 + 2026-07-31 migration
        scripts) and reconciled clean.
      - Read/write paths (GetPdPlan.cs, SyncPdPlanActual.cs, UpdateBudgetItemRowMapping.cs) no
        longer reference odoo_mapping_code.
      - A full restore snapshot of every row's odoo_mapping_code value at drop time is saved
        in 2026-07-31_odoo_mapping_code_restore_snapshot.sql -- that is the ONLY way to get
        this data back after running this script (short of a full DB backup restore).

    Do not run this before that snapshot exists.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH('dbo.MasBudgetItemRow', 'odoo_mapping_code') IS NOT NULL
    BEGIN
        ALTER TABLE dbo.MasBudgetItemRow DROP COLUMN odoo_mapping_code;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
