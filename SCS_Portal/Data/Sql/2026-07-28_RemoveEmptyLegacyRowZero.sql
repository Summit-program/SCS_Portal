-- Removes only empty legacy TrnBudgetMonth rows created before budget_item_row_r
-- existed. This migration is intentionally limited to June 2026.
--
-- Safety rules:
--   * only budget_item_row_r = 0 rows are considered;
--   * Plan and Actual must both be NULL;
--   * no TrnBudgetMonthVersion may exist;
--   * related TrnBudgetWeek rows must have no Plan, Actual, remark, or freeze state;
--   * no TrnBudgetWeekVersion may exist.
--
-- The script is transactional. It is not run by the application automatically.
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

IF OBJECT_ID('tempdb..#LegacyEmptyMonthRows') IS NOT NULL
    DROP TABLE #LegacyEmptyMonthRows;

SELECT m.budget_month_id
INTO #LegacyEmptyMonthRows
FROM TrnBudgetMonth AS m
WHERE m.budget_year = 2026
  AND m.budget_month_no = 6
  AND m.budget_item_row_r = 0
  AND m.budget_month_plan IS NULL
  AND m.budget_month_actual IS NULL
  AND NOT EXISTS (
      SELECT 1
      FROM TrnBudgetMonthVersion AS mv
      WHERE mv.budget_month_id = m.budget_month_id
  )
  AND NOT EXISTS (
      SELECT 1
      FROM TrnBudgetWeek AS w
      WHERE w.budget_month_id = m.budget_month_id
        AND (
            w.budget_week_plan IS NOT NULL
            OR w.budget_week_actual IS NOT NULL
            OR w.budget_week_remark IS NOT NULL
            OR w.budget_week_isfrozen = 1
        )
  )
  AND NOT EXISTS (
      SELECT 1
      FROM TrnBudgetWeek AS w
      INNER JOIN TrnBudgetWeekVersion AS wv
          ON wv.budget_week_id = w.budget_week_id
      WHERE w.budget_month_id = m.budget_month_id
  );

-- Review the exact rows selected before the deletes.
SELECT budget_month_id
FROM #LegacyEmptyMonthRows
ORDER BY budget_month_id;

-- Delete child week scaffolding first, then the legacy month rows.
DELETE w
FROM TrnBudgetWeek AS w
INNER JOIN #LegacyEmptyMonthRows AS x
    ON x.budget_month_id = w.budget_month_id;

DELETE m
FROM TrnBudgetMonth AS m
INNER JOIN #LegacyEmptyMonthRows AS x
    ON x.budget_month_id = m.budget_month_id;

-- Confirm that the selected legacy rows and their week scaffolding are gone.
SELECT
    (SELECT COUNT(*)
     FROM TrnBudgetMonth AS m
     INNER JOIN #LegacyEmptyMonthRows AS x
         ON x.budget_month_id = m.budget_month_id) AS RemainingMonthRows,
    (SELECT COUNT(*)
     FROM TrnBudgetWeek AS w
     INNER JOIN #LegacyEmptyMonthRows AS x
         ON x.budget_month_id = w.budget_month_id) AS RemainingWeekRows;

COMMIT TRANSACTION;

