/*
    Sale Forecast Odoo mapping change.

    SCS Part     = invoice-line name starts with [FG-
    Trading part = invoice-line name starts with [PT-
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE r
    SET r.actual_source_type = N'OdooInvoiceLineNamePrefix',
        r.odoo_mapping_code = CASE
            WHEN LOWER(LTRIM(RTRIM(i.budget_item_name))) = N'scs part' THEN N'[FG-%'
            WHEN LOWER(LTRIM(RTRIM(i.budget_item_name))) = N'trading part' THEN N'[PT-%'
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
      AND r.budget_item_unit IN (N'Pcs', N'Baht')
      AND LOWER(LTRIM(RTRIM(i.budget_item_name))) IN (N'scs part', N'trading part')
      AND c.budget_category_name LIKE N'1.%Sale Forecast%';

    IF @@ROWCOUNT <> 4
    BEGIN
        RAISERROR('Expected 4 Sale Forecast mapping rows to update.', 16, 1);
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

SELECT i.budget_item_name,
       r.budget_item_unit,
       r.actual_source_type,
       r.odoo_mapping_code
FROM dbo.MasBudgetItemRow r
INNER JOIN dbo.MasBudgetItem i
    ON i.budget_item_id = r.budget_item_id
WHERE LOWER(LTRIM(RTRIM(i.budget_item_name))) IN (N'scs part', N'trading part')
  AND r.budget_item_unit IN (N'Pcs', N'Baht')
ORDER BY i.budget_item_name, r.budget_item_row_order;
