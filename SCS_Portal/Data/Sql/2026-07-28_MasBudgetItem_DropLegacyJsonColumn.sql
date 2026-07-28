/*
    Final normalized-row cleanup.

    Removes the legacy JSON column after MasBudgetItemRow has been migrated
    and the application has been verified against the normalized schema.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.MasBudgetItemRow', N'U') IS NULL
    BEGIN
        RAISERROR('MasBudgetItemRow does not exist. Cleanup stopped.', 16, 1);
    END;

    IF NOT EXISTS (SELECT 1 FROM dbo.MasBudgetItemRow)
    BEGIN
        RAISERROR('MasBudgetItemRow contains no rows. Cleanup stopped.', 16, 1);
    END;

    IF COL_LENGTH(N'dbo.MasBudgetItem', N'budget_item_rows') IS NOT NULL
    BEGIN
        DECLARE @dropDefaultConstraints NVARCHAR(MAX) = N'';

        SELECT @dropDefaultConstraints =
            @dropDefaultConstraints
            + N'ALTER TABLE dbo.MasBudgetItem DROP CONSTRAINT '
            + QUOTENAME(dc.name)
            + N';'
        FROM sys.default_constraints dc
        INNER JOIN sys.columns c
            ON c.default_object_id = dc.object_id
        INNER JOIN sys.tables t
            ON t.object_id = c.object_id
        INNER JOIN sys.schemas s
            ON s.schema_id = t.schema_id
        WHERE s.name = N'dbo'
          AND t.name = N'MasBudgetItem'
          AND c.name = N'budget_item_rows';

        IF @dropDefaultConstraints <> N''
        BEGIN
            EXEC sys.sp_executesql @dropDefaultConstraints;
        END;

        ALTER TABLE dbo.MasBudgetItem
            DROP COLUMN budget_item_rows;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
    BEGIN
        ROLLBACK TRANSACTION;
    END;

    DECLARE @errorMessage NVARCHAR(2048) = ERROR_MESSAGE();
    RAISERROR('%s', 16, 1, @errorMessage);
END CATCH;

-- Expected result after successful execution: 0
SELECT COUNT(*) AS LegacyJsonColumnPresent
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = N'dbo'
  AND TABLE_NAME = N'MasBudgetItem'
  AND COLUMN_NAME = N'budget_item_rows';
