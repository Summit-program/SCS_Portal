/*
    ONE-TIME migration. Backfills MasBudgetItemRowMapping (created by
    2026-07-30_MasBudgetItemRowMapping_CreateAndMigrate.sql for ExpenseGlGroup/
    ExpenseGlAccountCode) with OdooInvoiceLineNamePrefix / OdooMrpProduction rows too -- the
    two source types that migration deliberately left out because they were, at the time,
    still read directly off odoo_mapping_code by SyncPdPlanActual.cs.

    Prerequisite: MasBudgetItemRowMapping must already exist (run the 2026-07-30 script first
    if it hasn't been run in this environment).

    odoo_mapping_code is still NOT dropped by this script -- see
    2026-07-31_odoo_mapping_code_restore_snapshot.sql (generated separately, saved in
    the implementation log) before ever dropping it.

    These two source types are always single-value (never a pipe list) -- see
    SyncPdPlanActual.cs's PdPlanActualTarget.ActualKey, which assumes exactly one code per
    row for them. This script still runs the same XML-based split as the 2026-07-30 script
    as a defensive measure, in case any stored value unexpectedly contains a "|".
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.MasBudgetItemRowMapping', N'U') IS NULL
    BEGIN
        THROW 50000, 'MasBudgetItemRowMapping does not exist -- run 2026-07-30_MasBudgetItemRowMapping_CreateAndMigrate.sql first.', 1;
    END;

    INSERT INTO dbo.MasBudgetItemRowMapping (budget_item_row_id, mapping_type, mapping_code, created_by)
    SELECT
        r.budget_item_row_id,
        r.actual_source_type,
        LTRIM(RTRIM(s.code_value)),
        N'System (Sale Forecast/MRP pipe-to-child-table migration)'
    FROM dbo.MasBudgetItemRow r
    CROSS APPLY
    (
        SELECT node.value('.', 'nvarchar(200)') AS code_value
        FROM
        (
            SELECT CAST(
                N'<v>' + REPLACE
                (
                    REPLACE(REPLACE(REPLACE(r.odoo_mapping_code, N'&', N'&amp;'), N'<', N'&lt;'), N'>', N'&gt;'),
                    N'|', N'</v><v>'
                ) + N'</v>' AS XML
            ) AS xml_list
        ) AS wrapped
        CROSS APPLY wrapped.xml_list.nodes(N'/v') AS t(node)
    ) s
    WHERE r.actual_source_type IN (N'OdooInvoiceLineNamePrefix', N'OdooMrpProduction')
      AND r.odoo_mapping_code IS NOT NULL
      AND LTRIM(RTRIM(s.code_value)) <> N''
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.MasBudgetItemRowMapping m
          WHERE m.budget_item_row_id = r.budget_item_row_id
            AND m.mapping_code = LTRIM(RTRIM(s.code_value))
      );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
