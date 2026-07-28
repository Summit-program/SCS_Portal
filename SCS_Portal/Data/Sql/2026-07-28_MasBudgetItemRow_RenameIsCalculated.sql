/*
    Renames MasBudgetItemRow.is_calculated -> budget_item_iscalculated to match
    MasBudgetItemRowModel.

    Idempotent. No-op on databases created by the corrected
    2026-07-24_MasBudgetItemRow_CreateAndMigrate.sql, which already uses the new
    name. Does not rename the DF_MasBudgetItemRow_IsCalculated default
    constraint; that name is cosmetic and stays as-is everywhere.

    Expected result: RenamedColumnPresent = 1, LegacyColumnPresent = 0.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.MasBudgetItemRow', N'U') IS NULL
    THROW 51000, 'dbo.MasBudgetItemRow does not exist. Run 2026-07-24_MasBudgetItemRow_CreateAndMigrate.sql first.', 1;

IF COL_LENGTH(N'dbo.MasBudgetItemRow', N'is_calculated') IS NOT NULL
   AND COL_LENGTH(N'dbo.MasBudgetItemRow', N'budget_item_iscalculated') IS NULL
BEGIN
    EXEC sp_rename
        @objname = N'dbo.MasBudgetItemRow.is_calculated',
        @newname = N'budget_item_iscalculated',
        @objtype = N'COLUMN';
END;

SELECT
    CASE WHEN COL_LENGTH(N'dbo.MasBudgetItemRow', N'budget_item_iscalculated') IS NOT NULL
         THEN 1 ELSE 0 END AS RenamedColumnPresent,
    CASE WHEN COL_LENGTH(N'dbo.MasBudgetItemRow', N'is_calculated') IS NOT NULL
         THEN 1 ELSE 0 END AS LegacyColumnPresent;
