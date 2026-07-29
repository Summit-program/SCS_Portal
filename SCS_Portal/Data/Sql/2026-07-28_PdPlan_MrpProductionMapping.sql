/*
    Map PDPlan TP/CT production rows to Odoo mrp.production.

    Mapping code format:
      TP_OK_QTY = name/origin contains "TP", sum ok_qty
      TP_NG_QTY = name/origin contains "TP", sum ng_qty
      CT_OK_QTY = name/origin contains "CT", sum ok_qty
      CT_NG_QTY = name/origin contains "CT", sum ng_qty

    The C# sync interprets the suffix and uses date_finished with the
    Thailand-to-Odoo UTC window: 17:00:00 through 16:59:59.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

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
    INNER JOIN dbo.MasBudgetItem i
        ON i.budget_item_id = r.budget_item_id
    INNER JOIN dbo.MasBudgetCategory c
        ON c.budget_category_id = i.budget_category_id
    WHERE i.budget_item_isactive = 1
      AND r.budget_item_row_isactive = 1
      AND r.budget_item_iscalculated = 0
      AND r.budget_item_unit = N'Pcs'
      AND LOWER(LTRIM(RTRIM(i.budget_item_name))) IN
          (N'3.3 pd-plan (tp)', N'ng tp', N'3.4 pd-plan (ct)', N'ng ct')
      AND c.budget_category_name LIKE N'3.%';

    IF @@ROWCOUNT <> 4
    BEGIN
        RAISERROR('Expected 4 TP/CT mrp.production mapping rows to update.', 16, 1);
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

SELECT
    c.budget_category_name,
    i.budget_item_id,
    i.budget_item_name,
    r.budget_item_row_id,
    r.budget_item_row_r,
    r.budget_item_unit,
    r.actual_source_type,
    r.odoo_mapping_code,
    r.budget_item_iscalculated,
    r.budget_item_row_isactive
FROM dbo.MasBudgetItemRow r
INNER JOIN dbo.MasBudgetItem i
    ON i.budget_item_id = r.budget_item_id
INNER JOIN dbo.MasBudgetCategory c
    ON c.budget_category_id = i.budget_category_id
WHERE LOWER(LTRIM(RTRIM(i.budget_item_name))) IN
      (N'3.3 pd-plan (tp)', N'ng tp', N'3.4 pd-plan (ct)', N'ng ct')
ORDER BY i.budget_item_name, r.budget_item_row_order;
