/*
    ONE-TIME seed. Wires the four PD-Plan (FM) rows to the OdooMrpRawMaterial actual source.

    FM production is identified by the MO's raw components, not by its name/origin:
        ("state","=","done")
        ("date_finished",">=", <prev day 17:00>)
        ("date_finished","<=", <day 16:59:59>)
        ("move_raw_ids.product_id","ilike","RM-")

    The four metrics, all derived from that one population (see
    SyncPdPlanActual.cs ReadMrpRawMaterialActualAsync):

        rid 17  item  7  r=26  Kgs   PD output (Good+NG)         (material_use_qty + scrap_qty) / 1000
        rid 18  item  8  r=27  Kgs   Setup                        setup_qty / 1000
        rid 20  item  9  r=29  Pcs   Total used (Good+Setup) Pcs  qty_produced
        rid 23  item 10  r=30  Pcs   NG FM                        ng_qty
        rid 22  item 10  r=32  Baht  NG FM [Baht]                 material_value + material_setup_scrap_value

    NG FM [Baht] deliberately holds the FULL FM material value, not only the NG portion --
    that is what the business reports in this cell despite the row label.

    "Total used (Good+Setup)" Kgs (rid 19, r=28) is NOT seeded: PDPlan.cshtml deriveSection3()
    already computes it as PD output + Setup at render time. %NG (rid 21, r=31) is likewise
    derived in the view (applyNgRate: NG FM Pcs / Total used Pcs) and needs no mapping -- it
    stays blank only while its divisor is unmapped.

    No reason_id filter applies here (unlike OdooMrpProduction's ng_qty): every NG piece on an
    RM- run is counted.

    Rows are matched by (budget_item_id, budget_item_row_r) rather than by budget_item_row_id so
    this script can be replayed on production, where the identity values differ.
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
        mapping_code        NVARCHAR(200)
    );

    INSERT INTO @seed (budget_item_id, budget_item_row_r, expected_unit, mapping_code)
    VALUES
        ( 7, 26, N'Kgs',  N'RM-_PD_OUT_KG'),
        ( 8, 27, N'Kgs',  N'RM-_SETUP_KG'),
        ( 9, 29, N'Pcs',  N'RM-_TOTAL_USED_PCS'),
        (10, 30, N'Pcs',  N'RM-_NG_QTY'),
        (10, 32, N'Baht', N'RM-_VALUE_BAHT');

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
        THROW 50001, 'One or more PD-Plan (FM) target rows were not found with the expected unit -- check MasBudgetItemRow before seeding.', 1;
    END;

    UPDATE r
       SET r.actual_source_type = N'OdooMrpRawMaterial',
           r.modified_by        = N'System (PD-Plan FM RM- actual seed)',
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
           N'OdooMrpRawMaterial',
           s.mapping_code,
           N'System (PD-Plan FM RM- actual seed)'
    FROM @seed s
    JOIN dbo.MasBudgetItemRow r
      ON r.budget_item_id    = s.budget_item_id
     AND r.budget_item_row_r = s.budget_item_row_r
     AND r.budget_item_row_isactive = 1;

    COMMIT TRANSACTION;

    SELECT r.budget_item_row_id AS rid,
           r.budget_item_id     AS item_id,
           r.budget_item_row_r  AS r_,
           r.budget_item_unit   AS unit,
           r.actual_source_type AS source_type,
           m.mapping_code       AS mapping_code
    FROM dbo.MasBudgetItemRow r
    JOIN dbo.MasBudgetItemRowMapping m
      ON m.budget_item_row_id = r.budget_item_row_id
    WHERE r.actual_source_type = N'OdooMrpRawMaterial'
    ORDER BY r.budget_item_id, r.budget_item_row_r;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
