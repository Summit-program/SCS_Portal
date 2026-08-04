/*
    ONE-TIME seed. Wires the PD-Plan "Category 4 (Materials) / WIP-FG" rows to the four
    Odoo stock-valuation actual sources added in SyncPdPlanActual.cs (commit f0fff6b):

        OdooStockValuationLayer            Purchase FG            categ_id.name (goods receipt, "reference =ilike GR%")
        OdooStockValuationBeginningBalance Beginning raw material stock at period start
        OdooStockValuationProductCode      Add: Purchase in Month PD  product-code prefix
        OdooImportChargeFg                 Import expenses        fixed account/name-prefix (see ReadImportChargeFgActualAsync)

    Codes taken from the reference DB where these rows already resolve:

        item  r     unit  source                              mapping_code
        ----  ----  ----  ----------------------------------  ---------------------
          4   18    Baht  OdooStockValuationLayer             WORK_IN_PROCESS_TRADING
          4   17    Pcs   OdooStockValuationLayer             WORK_IN_PROCESS_TRADING
         29   68    Baht  OdooStockValuationBeginningBalance  39
         29   67    Kgs   OdooStockValuationBeginningBalance  39
          5   19    Baht  OdooImportChargeFg                  ImportChargeFG
         30   69    Kgs   OdooStockValuationProductCode       RM%

    NOT seeded here: "Add: Purchase in Month PD" [Baht] (reference item 30, r 3001). That
    MasBudgetItemRow does not exist in every DB -- it was added out of band and never seeded,
    so mapping it would THROW. Create the row first (mirror the Kgs sibling r 69), then add it
    to @seed below.

    Rows are matched by (budget_item_id, budget_item_row_r), not budget_item_row_id, so the
    script replays on any DB where the identity values differ -- same pattern as
    2026-08-03_PdPlanFm_OdooMrpRawMaterial_Seed.sql.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.MasBudgetItemRowMapping', N'U') IS NULL
    BEGIN
        THROW 50000, 'MasBudgetItemRowMapping does not exist -- run the 2026-07-30 script first.', 1;
    END;

    DECLARE @seed TABLE
    (
        budget_item_id      INT,
        budget_item_row_r   INT,
        expected_unit       NVARCHAR(100),
        source_type         NVARCHAR(100),
        mapping_code        NVARCHAR(200)
    );

    INSERT INTO @seed (budget_item_id, budget_item_row_r, expected_unit, source_type, mapping_code)
    VALUES
        ( 4, 18, N'Baht', N'OdooStockValuationLayer',            N'WORK_IN_PROCESS_TRADING'),
        ( 4, 17, N'Pcs',  N'OdooStockValuationLayer',            N'WORK_IN_PROCESS_TRADING'),
        (29, 68, N'Baht', N'OdooStockValuationBeginningBalance', N'39'),
        (29, 67, N'Kgs',  N'OdooStockValuationBeginningBalance', N'39'),
        ( 5, 19, N'Baht', N'OdooImportChargeFg',                 N'ImportChargeFG'),
        (30, 69, N'Kgs',  N'OdooStockValuationProductCode',      N'RM%');

    -- Fail loudly rather than silently mapping nothing if the row layout has drifted.
    IF EXISTS
    (
        SELECT 1
        FROM @seed s
        LEFT JOIN dbo.MasBudgetItemRow r
               ON r.budget_item_id    = s.budget_item_id
              AND r.budget_item_row_r = s.budget_item_row_r
              AND r.budget_item_row_isactive = 1
              AND r.budget_item_unit  = s.expected_unit
        WHERE r.budget_item_row_id IS NULL
    )
    BEGIN
        THROW 50001, 'One or more stock-valuation target rows were not found with the expected unit -- check MasBudgetItemRow before seeding.', 1;
    END;

    UPDATE r
       SET r.actual_source_type = s.source_type,
           r.modified_by        = N'System (PD-Plan stock-valuation actual seed)',
           r.modified_date      = GETDATE()
    FROM dbo.MasBudgetItemRow r
    JOIN @seed s
      ON s.budget_item_id    = r.budget_item_id
     AND s.budget_item_row_r = r.budget_item_row_r
    WHERE r.budget_item_row_isactive = 1;

    -- These rows are single-value by contract, so any pre-existing mapping is replaced wholesale.
    DELETE m
    FROM dbo.MasBudgetItemRowMapping m
    JOIN dbo.MasBudgetItemRow r
      ON r.budget_item_row_id = m.budget_item_row_id
    JOIN @seed s
      ON s.budget_item_id    = r.budget_item_id
     AND s.budget_item_row_r = r.budget_item_row_r;

    INSERT INTO dbo.MasBudgetItemRowMapping (budget_item_row_id, mapping_type, mapping_code, created_by)
    SELECT r.budget_item_row_id,
           s.source_type,
           s.mapping_code,
           N'System (PD-Plan stock-valuation actual seed)'
    FROM @seed s
    JOIN dbo.MasBudgetItemRow r
      ON r.budget_item_id    = s.budget_item_id
     AND r.budget_item_row_r = s.budget_item_row_r
     AND r.budget_item_row_isactive = 1;

    COMMIT TRANSACTION;

    SELECT i.budget_item_name  AS item,
           r.budget_item_unit  AS unit,
           r.budget_item_id    AS item_id,
           r.budget_item_row_r AS r_,
           r.actual_source_type AS source_type,
           m.mapping_code      AS mapping_code
    FROM dbo.MasBudgetItemRow r
    JOIN dbo.MasBudgetItem i ON i.budget_item_id = r.budget_item_id
    JOIN dbo.MasBudgetItemRowMapping m ON m.budget_item_row_id = r.budget_item_row_id
    WHERE r.actual_source_type IN
        (N'OdooStockValuationLayer', N'OdooStockValuationBeginningBalance',
         N'OdooStockValuationProductCode', N'OdooImportChargeFg')
    ORDER BY r.actual_source_type, r.budget_item_row_r;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
