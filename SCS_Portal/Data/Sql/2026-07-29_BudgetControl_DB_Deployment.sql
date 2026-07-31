/*
    SCS Portal Budget Control - combined database deployment

    Run this file once after the normal base schema and MasBudget seed data exist.
    It is intended for a new database that still has MasBudgetItem.budget_item_rows.

    This file includes:
      1. MasBudgetItemRow creation and JSON migration
      2. Normalized calculated-column naming
      3. TrnBudgetWeek actual override column
      4. Sale Forecast, TP/CT, Expense GL-group, and account-code mappings
      5. Category 6 EN/PN/TC/TL item permissions
      6. Legacy JSON removal after normalized migration

    The June 2026 cleanup delete is intentionally excluded because it is
    data-specific and should not run automatically on another database.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

/* ================================================================
   1. Create MasBudgetItemRow and migrate legacy JSON rows
   ================================================================ */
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

    IF COL_LENGTH(N'dbo.MasBudgetItemRow', N'budget_item_iscalculated') IS NULL
       AND COL_LENGTH(N'dbo.MasBudgetItemRow', N'is_calculated') IS NOT NULL
    BEGIN
        EXEC sp_rename
            @objname = N'dbo.MasBudgetItemRow.is_calculated',
            @newname = N'budget_item_iscalculated',
            @objtype = N'COLUMN';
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
            ON dbo.MasBudgetItemRow (budget_item_id, budget_item_row_order);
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
            CONVERT(INT, JSON_VALUE(i.budget_item_rows,
                '$[' + CONVERT(VARCHAR(10), n.n) + '].r')) AS r,
            ISNULL(JSON_VALUE(i.budget_item_rows,
                '$[' + CONVERT(VARCHAR(10), n.n) + '].unit'), N'') AS unit,
            ISNULL(JSON_VALUE(i.budget_item_rows,
                '$[' + CONVERT(VARCHAR(10), n.n) + '].kind'), N'data') AS kind,
            JSON_VALUE(i.budget_item_rows,
                '$[' + CONVERT(VARCHAR(10), n.n) + '].color') AS color,
            ISNULL(CONVERT(INT, JSON_VALUE(i.budget_item_rows,
                '$[' + CONVERT(VARCHAR(10), n.n) + '].indent')), 0) AS indent
        FROM dbo.MasBudgetItem i
        CROSS JOIN NumberSeries n
        WHERE ISJSON(i.budget_item_rows) = 1
          AND JSON_QUERY(i.budget_item_rows,
              '$[' + CONVERT(VARCHAR(10), n.n) + ']') IS NOT NULL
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
        p.budget_item_id,
        p.r,
        p.row_order,
        p.unit,
        p.kind,
        p.color,
        p.indent,
        0,
        SYSTEM_USER,
        SYSDATETIME()
    FROM ParsedRows p
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM dbo.MasBudgetItemRow existing
        WHERE existing.budget_item_id = p.budget_item_id
          AND existing.budget_item_row_order = p.row_order
    )
    OPTION (MAXRECURSION 1000);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

/* ================================================================
   2. Add Actual override column
   ================================================================ */
IF COL_LENGTH(N'dbo.TrnBudgetWeek', N'budget_week_actual_override') IS NULL
BEGIN
    ALTER TABLE dbo.TrnBudgetWeek
        ADD budget_week_actual_override DECIMAL(18, 2) NULL;
END;

/* ================================================================
   3. Sale Forecast name-prefix mappings
   ================================================================ */
BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET r.actual_source_type = N'OdooInvoiceLineNamePrefix',
        r.odoo_mapping_code = CASE LOWER(LTRIM(RTRIM(i.budget_item_name)))
            WHEN N'scs part' THEN N'[FG-%'
            WHEN N'trading part' THEN N'[PT-%'
        END,
        r.modified_by = SYSTEM_USER,
        r.modified_date = GETDATE()
    FROM dbo.MasBudgetItemRow r
    INNER JOIN dbo.MasBudgetItem i ON i.budget_item_id = r.budget_item_id
    INNER JOIN dbo.MasBudgetCategory c ON c.budget_category_id = i.budget_category_id
    WHERE i.budget_item_isactive = 1
      AND r.budget_item_row_isactive = 1
      AND r.budget_item_iscalculated = 0
      AND r.budget_item_unit IN (N'Pcs', N'Baht')
      AND LOWER(LTRIM(RTRIM(i.budget_item_name))) IN (N'scs part', N'trading part')
      AND c.budget_category_name LIKE N'1.%Sale Forecast%';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

/* ================================================================
   4. TP/CT MRP production mappings
   ================================================================ */
BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET r.actual_source_type = N'OdooMrpProduction',
        r.odoo_mapping_code = CASE LOWER(LTRIM(RTRIM(i.budget_item_name)))
            WHEN N'3.3 pd-plan (tp)' THEN N'TP_OK_QTY'
            WHEN N'ng tp' THEN N'TP_NG_QTY'
            WHEN N'3.4 pd-plan (ct)' THEN N'CT_OK_QTY'
            WHEN N'ng ct' THEN N'CT_NG_QTY'
        END,
        r.modified_by = SYSTEM_USER,
        r.modified_date = GETDATE()
    FROM dbo.MasBudgetItemRow r
    INNER JOIN dbo.MasBudgetItem i ON i.budget_item_id = r.budget_item_id
    INNER JOIN dbo.MasBudgetCategory c ON c.budget_category_id = i.budget_category_id
    WHERE i.budget_item_isactive = 1
      AND r.budget_item_row_isactive = 1
      AND r.budget_item_iscalculated = 0
      AND r.budget_item_unit = N'Pcs'
      AND LOWER(LTRIM(RTRIM(i.budget_item_name))) IN
          (N'3.3 pd-plan (tp)', N'ng tp', N'3.4 pd-plan (ct)', N'ng ct')
      AND c.budget_category_name LIKE N'3.%';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

/* ================================================================
   5. Category 5.2 Expense Summary GL-group mappings
   ================================================================ */
BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET r.actual_source_type = N'ExpenseGlGroup',
        r.odoo_mapping_code = CASE LTRIM(RTRIM(i.budget_item_name))
            WHEN N'Direct labor'
                THEN N'6. COGS - Direct labor (Wages +Welfare)'
            WHEN N'Direct labor-OT'
                THEN N'7. COGS - Direct OT'
            WHEN N'Indirect labor'
                THEN N'8. COGS - Indirect labor (Wages +Welfare)'
            WHEN N'Indirect labor-OT'
                THEN N'9. COGS - Indirect labor OT'
            WHEN N'Bonus &Employee benefit obligation'
                THEN N'10. COGS - Bonus|11.COGS - Bonus'
            WHEN N'Depreciation'
                THEN N'12. COGS - Depreciation'
        END,
        r.modified_by = SYSTEM_USER,
        r.modified_date = GETDATE()
    FROM dbo.MasBudgetItemRow r
    INNER JOIN dbo.MasBudgetItem i ON i.budget_item_id = r.budget_item_id
    WHERE i.budget_category_id = 5
      AND i.budget_item_isactive = 1
      AND r.budget_item_row_isactive = 1
      AND r.budget_item_iscalculated = 0
      AND r.budget_item_unit = N'Baht'
      AND LTRIM(RTRIM(i.budget_item_name)) IN
      (
          N'Direct labor', N'Direct labor-OT', N'Indirect labor',
          N'Indirect labor-OT', N'Bonus &Employee benefit obligation',
          N'Depreciation'
      );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

/* ================================================================
   6. Category 5.2 Expense Summary account-code mappings
   ================================================================ */
BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET r.actual_source_type = N'ExpenseGlAccountCode',
        r.odoo_mapping_code = CASE LTRIM(RTRIM(i.budget_item_name))
            WHEN N'Oil lubricant' THEN N'64100'
            WHEN N'Machine Part /Repair & maintenance'
                THEN N'64101|64102|64103|64104|64105|64106|64107'
        END,
        r.modified_by = SYSTEM_USER,
        r.modified_date = GETDATE()
    FROM dbo.MasBudgetItemRow r
    INNER JOIN dbo.MasBudgetItem i ON i.budget_item_id = r.budget_item_id
    WHERE i.budget_category_id = 5
      AND i.budget_item_isactive = 1
      AND r.budget_item_row_isactive = 1
      AND r.budget_item_iscalculated = 0
      AND r.budget_item_unit = N'Baht'
      AND LTRIM(RTRIM(i.budget_item_name)) IN
          (N'Oil lubricant', N'Machine Part /Repair & maintenance');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

/* ================================================================
   7. Category 6 item permissions: EN, PN, TC, TL
   ================================================================ */
DECLARE @Category6Departments TABLE
(
    dept_code NVARCHAR(50) NOT NULL PRIMARY KEY
);

INSERT INTO @Category6Departments (dept_code)
VALUES (N'EN'), (N'PN'), (N'TC'), (N'TL');

UPDATE m
SET m.budget_item_edit_dept_isactive = 1,
    m.modified_by = SYSTEM_USER,
    m.modified_date = GETDATE()
FROM dbo.MasBudgetItemEditDept m
INNER JOIN dbo.MasBudgetItem i ON i.budget_item_id = m.budget_item_id
INNER JOIN @Category6Departments d
    ON UPPER(LTRIM(RTRIM(m.budget_item_edit_dept_code))) = d.dept_code
WHERE i.budget_category_id = 6;

INSERT INTO dbo.MasBudgetItemEditDept
(
    budget_item_id,
    budget_item_edit_dept_code,
    budget_item_edit_dept_isactive,
    created_by,
    created_date
)
SELECT
    i.budget_item_id,
    d.dept_code,
    1,
    SYSTEM_USER,
    GETDATE()
FROM dbo.MasBudgetItem i
CROSS JOIN @Category6Departments d
WHERE i.budget_category_id = 6
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.MasBudgetItemEditDept m
      WHERE m.budget_item_id = i.budget_item_id
        AND UPPER(LTRIM(RTRIM(m.budget_item_edit_dept_code))) = d.dept_code
  );

/* ================================================================
   8. Remove legacy JSON after successful normalized migration
   ================================================================ */
BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.MasBudgetItemRow', N'U') IS NULL
        THROW 51001, 'MasBudgetItemRow does not exist. JSON cleanup stopped.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.MasBudgetItemRow)
        THROW 51002, 'MasBudgetItemRow contains no rows. JSON cleanup stopped.', 1;

    IF COL_LENGTH(N'dbo.MasBudgetItem', N'budget_item_rows') IS NOT NULL
    BEGIN
        DECLARE @dropDefaultConstraints NVARCHAR(MAX) = N'';

        SELECT @dropDefaultConstraints = @dropDefaultConstraints
            + N'ALTER TABLE dbo.MasBudgetItem DROP CONSTRAINT '
            + QUOTENAME(dc.name) + N';'
        FROM sys.default_constraints dc
        INNER JOIN sys.columns c ON c.default_object_id = dc.object_id
        INNER JOIN sys.tables t ON t.object_id = c.object_id
        INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
        WHERE s.name = N'dbo'
          AND t.name = N'MasBudgetItem'
          AND c.name = N'budget_item_rows';

        IF @dropDefaultConstraints <> N''
            EXEC sys.sp_executesql @dropDefaultConstraints;

        ALTER TABLE dbo.MasBudgetItem DROP COLUMN budget_item_rows;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

/* ================================================================
   Verification
   ================================================================ */
SELECT
    CASE WHEN OBJECT_ID(N'dbo.MasBudgetItemRow', N'U') IS NOT NULL THEN 1 ELSE 0 END
        AS MasBudgetItemRowPresent,
    CASE WHEN COL_LENGTH(N'dbo.MasBudgetItemRow', N'budget_item_iscalculated') IS NOT NULL
         THEN 1 ELSE 0 END AS CalculatedColumnPresent,
    CASE WHEN COL_LENGTH(N'dbo.MasBudgetItem', N'budget_item_rows') IS NULL
         THEN 1 ELSE 0 END AS LegacyJsonColumnRemoved,
    CASE WHEN COL_LENGTH(N'dbo.TrnBudgetWeek', N'budget_week_actual_override') IS NOT NULL
         THEN 1 ELSE 0 END AS ActualOverrideColumnPresent;

SELECT
    c.budget_category_name,
    i.budget_item_id,
    i.budget_item_name,
    r.budget_item_unit,
    r.actual_source_type,
    r.odoo_mapping_code
FROM dbo.MasBudgetItemRow r
INNER JOIN dbo.MasBudgetItem i ON i.budget_item_id = r.budget_item_id
INNER JOIN dbo.MasBudgetCategory c ON c.budget_category_id = i.budget_category_id
WHERE r.actual_source_type IS NOT NULL
ORDER BY c.budget_category_displayorder, i.budget_item_displayorder, r.budget_item_row_order;

SELECT
    i.budget_item_id,
    i.budget_item_name,
    m.budget_item_edit_dept_code,
    m.budget_item_edit_dept_isactive
FROM dbo.MasBudgetItem i
INNER JOIN dbo.MasBudgetItemEditDept m ON m.budget_item_id = i.budget_item_id
WHERE i.budget_category_id = 6
ORDER BY i.budget_item_displayorder, m.budget_item_edit_dept_code;
