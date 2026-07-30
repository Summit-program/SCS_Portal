/*
    ONE-TIME migration. Creates MasBudgetItemRowMapping (the pipe-list -> child-table
    replacement for MasBudgetItemRow.odoo_mapping_code) and backfills it from existing
    ExpenseGlGroup / ExpenseGlAccountCode rows.

    odoo_mapping_code is NOT dropped by this script -- kept as a rollback net until the
    new table has been live for a while.

    OdooInvoiceLineNamePrefix / OdooMrpProduction rows are always single-value and are
    NOT migrated here -- they keep reading odoo_mapping_code directly, unchanged.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.MasBudgetItemRowMapping', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.MasBudgetItemRowMapping
        (
            mapping_id INT IDENTITY(1,1) NOT NULL
                CONSTRAINT PK_MasBudgetItemRowMapping PRIMARY KEY,

            budget_item_row_id INT NOT NULL,

            -- Denormalized copy of the parent row's actual_source_type at insert time.
            -- Lets the account-code uniqueness rule below be a plain filtered index
            -- instead of needing a join, since SQL Server filtered indexes can only
            -- reference columns on the indexed table itself.
            mapping_type NVARCHAR(100) NOT NULL,

            mapping_code NVARCHAR(200) NOT NULL,

            created_by NVARCHAR(100) NULL,
            created_date DATETIME2 NOT NULL
                CONSTRAINT DF_MasBudgetItemRowMapping_CreatedDate DEFAULT (SYSDATETIME()),

            CONSTRAINT FK_MasBudgetItemRowMapping_MasBudgetItemRow
                FOREIGN KEY (budget_item_row_id)
                REFERENCES dbo.MasBudgetItemRow (budget_item_row_id)
        );
    END;

    -- No duplicate code twice on the same row.
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'UX_MasBudgetItemRowMapping_Row_Code'
          AND object_id = OBJECT_ID(N'dbo.MasBudgetItemRowMapping')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_MasBudgetItemRowMapping_Row_Code
            ON dbo.MasBudgetItemRowMapping (budget_item_row_id, mapping_code);
    END;

    -- DB-enforced version of the duplicate-account-code check already done in app code
    -- (GetPdPlan.cs FindDuplicateAccountCodeMappings): the same account code cannot be
    -- claimed by two different budget items. Scoped to ExpenseGlAccountCode only -- GL-group
    -- names don't get this rule (one GL-group name can legitimately span multiple Odoo
    -- group IDs, and nothing today proves two PDPlan items can't intentionally share one).
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'UX_MasBudgetItemRowMapping_AccountCode_Unique'
          AND object_id = OBJECT_ID(N'dbo.MasBudgetItemRowMapping')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_MasBudgetItemRowMapping_AccountCode_Unique
            ON dbo.MasBudgetItemRowMapping (mapping_code)
            WHERE mapping_type = N'ExpenseGlAccountCode';
    END;

    -- Backfill from existing pipe-separated odoo_mapping_code values.
    -- STRING_SPLIT needs database compatibility level >= 130, which this database
    -- doesn't have, so this uses the older XML-based split instead (works at any
    -- compatibility level). Mapping codes are plain text (GL-group names / account
    -- numbers) with no XML metacharacters expected, but &/</> are escaped anyway
    -- before building the XML so an unexpected one can't break the split.
    INSERT INTO dbo.MasBudgetItemRowMapping (budget_item_row_id, mapping_type, mapping_code, created_by)
    SELECT
        r.budget_item_row_id,
        r.actual_source_type,
        LTRIM(RTRIM(s.code_value)),
        N'System (pipe-to-child-table migration)'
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
    WHERE r.actual_source_type IN (N'ExpenseGlGroup', N'ExpenseGlAccountCode')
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
