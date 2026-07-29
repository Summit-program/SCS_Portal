/*
    ONE-TIME migration. Superseded 2026-07-28.

    Do NOT re-run against a database where
    2026-07-28_MasBudgetItem_DropLegacyJsonColumn.sql has already run: this
    script reads MasBudgetItem.budget_item_rows, which that script drops. SQL
    Server binds column names at batch compile time, so the failure cannot be
    prevented with an IF guard.

    Fresh databases: run in date order — after
    2026-07-16_MasBudgetItem_AddRowsColumn.sql, before the 07-28 drop.
*/
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.MasBudgetItem
        WHERE budget_item_rows IS NOT NULL
          AND LTRIM(RTRIM(budget_item_rows)) <> N''
          AND ISJSON(budget_item_rows) <> 1
    )
    BEGIN
        THROW 51000, 'MasBudgetItem contains invalid budget_item_rows JSON.', 1;
    END;

    IF OBJECT_ID(N'dbo.MasBudgetItemRow', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.MasBudgetItemRow
        (
            budget_item_row_id INT IDENTITY(1,1) NOT NULL
                CONSTRAINT PK_MasBudgetItemRow PRIMARY KEY,

            budget_item_id INT NOT NULL,
            budget_item_row_r INT NULL,
            budget_item_row_order INT NOT NULL,

            budget_item_unit NVARCHAR(100) NOT NULL
                CONSTRAINT DF_MasBudgetItemRow_Unit DEFAULT (N''),

            budget_item_kind NVARCHAR(50) NOT NULL
                CONSTRAINT DF_MasBudgetItemRow_Kind DEFAULT (N'data'),

            budget_item_color NVARCHAR(50) NULL,
            budget_item_indent INT NOT NULL
                CONSTRAINT DF_MasBudgetItemRow_Indent DEFAULT (0),

            budget_item_iscalculated BIT NOT NULL
                CONSTRAINT DF_MasBudgetItemRow_IsCalculated DEFAULT (0),

            calculation_key NVARCHAR(100) NULL,
            actual_source_type NVARCHAR(100) NULL,
            odoo_mapping_code NVARCHAR(100) NULL,

            budget_item_row_isactive BIT NOT NULL
                CONSTRAINT DF_MasBudgetItemRow_IsActive DEFAULT (1),

            created_by NVARCHAR(100) NULL,
            created_date DATETIME2 NOT NULL
                CONSTRAINT DF_MasBudgetItemRow_CreatedDate DEFAULT (SYSDATETIME()),

            modified_by NVARCHAR(100) NULL,
            modified_date DATETIME2 NULL,

            CONSTRAINT FK_MasBudgetItemRow_MasBudgetItem
                FOREIGN KEY (budget_item_id)
                REFERENCES dbo.MasBudgetItem (budget_item_id)
        );
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'UX_MasBudgetItemRow_Item_Order'
          AND object_id = OBJECT_ID(N'dbo.MasBudgetItemRow')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_MasBudgetItemRow_Item_Order
            ON dbo.MasBudgetItemRow
            (
                budget_item_id,
                budget_item_row_order
            );
    END;

    ;WITH NumberSeries AS
    (
        SELECT 0 AS n

        UNION ALL

        SELECT n + 1
        FROM NumberSeries
        WHERE n < 999
    ),
    ParsedRows AS
    (
        SELECT
            i.budget_item_id,
            n.n + 1 AS row_order,

            CONVERT
            (
                INT,
                JSON_VALUE
                (
                    i.budget_item_rows,
                    '$[' + CONVERT(VARCHAR(10), n.n) + '].r'
                )
            ) AS r,

            ISNULL
            (
                JSON_VALUE
                (
                    i.budget_item_rows,
                    '$[' + CONVERT(VARCHAR(10), n.n) + '].unit'
                ),
                N''
            ) AS unit,

            ISNULL
            (
                JSON_VALUE
                (
                    i.budget_item_rows,
                    '$[' + CONVERT(VARCHAR(10), n.n) + '].kind'
                ),
                N'data'
            ) AS kind,

            JSON_VALUE
            (
                i.budget_item_rows,
                '$[' + CONVERT(VARCHAR(10), n.n) + '].color'
            ) AS color,

            ISNULL
            (
                CONVERT
                (
                    INT,
                    JSON_VALUE
                    (
                        i.budget_item_rows,
                        '$[' + CONVERT(VARCHAR(10), n.n) + '].indent'
                    )
                ),
                0
            ) AS indent
        FROM dbo.MasBudgetItem i
        CROSS JOIN NumberSeries n
        WHERE ISJSON(i.budget_item_rows) = 1
          AND JSON_QUERY
          (
              i.budget_item_rows,
              '$[' + CONVERT(VARCHAR(10), n.n) + ']'
          ) IS NOT NULL
    )
    INSERT INTO dbo.MasBudgetItemRow
    (
        budget_item_id,
        budget_item_row_r,
        budget_item_row_order,
        budget_item_unit,
        budget_item_kind,
        budget_item_color,
        budget_item_indent,
        budget_item_iscalculated,
        created_by,
        created_date
    )
    SELECT
        parsed.budget_item_id,
        parsed.r,
        parsed.row_order,
        parsed.unit,
        parsed.kind,
        parsed.color,
        parsed.indent,
        0,
        SYSTEM_USER,
        SYSDATETIME()
    FROM ParsedRows parsed
    WHERE NOT EXISTS
      (
          SELECT 1
          FROM dbo.MasBudgetItemRow existing
          WHERE existing.budget_item_id = parsed.budget_item_id
            AND existing.budget_item_row_order = parsed.row_order
      )
    OPTION (MAXRECURSION 1000);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
