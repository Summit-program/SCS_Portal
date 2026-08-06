/*
    ONE-TIME seed. Wires the two PD-Plan (FI) rows to the OdooMrpProduction actual source,
    exactly mirroring the TP block that has been live since 2026-07-28.

    FI production is identified by the MO's name/origin, same as TP/CT (see
    SyncPdPlanActual.cs ReadMrpProductionActualAsync):
        ("state","=","done")
        ("date_finished",">=", <prev day 17:00:00>)
        ("date_finished","<=", <day 16:59:59>)
        "|" ("name","ilike","FI") ("origin","ilike","FI")
    and, for the _NG_QTY code only, the extra
        "|" ("reason_id","=",false) ("reason_id","!=",47)

    The two seeded metrics:

        item 17  r=44  Pcs  3.5 PD-Plan (FI)  FI_OK_QTY  sum(ok_qty)
        item 18  r=45  Pcs  NG FI             FI_NG_QTY  sum(ng_qty)

    Token is the plain two letters "FI" -- deliberately identical in shape to TP/CT. Note that
    Odoo's ilike is a substring match, so a two-letter token is looser than TP/CT: any MO whose
    name or origin merely contains "fi" is counted. Narrow the code (e.g. "FI-") if the synced
    figures come back inflated.

    NG FI [%NG] (r=46) is NOT seeded: PDPlan.cshtml deriveSection3() / ExecDerive.cs
    ApplyExecNgRate compute it at render time from NG FI Pcs over its base Pcs. The NG FI Plan
    slot likewise stays rate-based (0.0062 x FI Pcs Plan) -- this mapping feeds Actual only.

    Side effect, expected: "Total NG (FM &TP&FI &Other)" (r=53) sums every NG Pcs row it finds
    (ApplyExecNgTotal), so a newly non-blank NG FI Actual flows into it, into Net Output, and
    into Executive Summary section 2's Total NG / %NG per FM.

    Mappings live in dbo.MasBudgetItemRowMapping -- the legacy MasBudgetItemRow.odoo_mapping_code
    column that 2026-07-28_PdPlan_MrpProductionMapping.sql wrote was dropped on 2026-07-31.

    Rows are matched by (budget_item_id, budget_item_row_r) rather than by budget_item_row_id so
    this script can be replayed on production, where the identity values differ.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
-- MasBudgetItemRowMapping carries a filtered unique index (UX_..._AccountCode_Unique), and any
-- DML against such a table requires these two ON. sqlcmd leaves QUOTED_IDENTIFIER OFF unless
-- invoked with -I, so set it here rather than relying on how the script is run.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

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
        (17, 44, N'Pcs', N'FI_OK_QTY'),
        (18, 45, N'Pcs', N'FI_NG_QTY');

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
        THROW 50001, 'One or more PD-Plan (FI) target rows were not found with the expected unit -- check MasBudgetItemRow before seeding.', 1;
    END;

    UPDATE r
       SET r.actual_source_type = N'OdooMrpProduction',
           r.modified_by        = N'System (PD-Plan FI actual seed)',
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
           N'OdooMrpProduction',
           s.mapping_code,
           N'System (PD-Plan FI actual seed)'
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
    WHERE r.actual_source_type = N'OdooMrpProduction'
    ORDER BY r.budget_item_id, r.budget_item_row_r;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
