-- TEST DATA: June 2026 · Week 1 Plan seeded from Excel column BI ("Wk 1 (1-7/6/26)")
-- Source: Work/2026-08 Budget plan Aug'26 and actual 1-24 Jul'26 support IT.xlsx (sheet "PD Plan").
-- Only the 39 INPUT cells are seeded (Excel constants + cross-period roll-forward
-- beginnings that the app treats as manual entry). Every FORMULA/derived cell is left for the
-- PDPlan.cshtml derive engine to compute, so this doubles as a formula test.
-- Idempotent: re-runnable (upserts by item_id + row_r for the month, week_no=1 for the week).
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @yr INT=2026, @mo INT=6, @wk INT=1, @by NVARCHAR(150)=N'excel-test-seed', @now DATETIME2=SYSDATETIME();

DECLARE @seed TABLE (item_id INT, row_r INT, pln DECIMAL(38,10));
INSERT INTO @seed (item_id,row_r,pln) VALUES
 (1,6,358847.0),
 (1,7,1018046.7450000029),
 (2,9,14492968.25),
 (2,10,16567214.25),
 (4,17,435100.0),
 (4,18,486212.0),
 (7,26,161927.36),
 (8,27,2752.76512),
 (9,29,14728864.0),
 (10,32,8459878.4),
 (13,38,15761225.0),
 (15,41,136750.0),
 (17,44,15475090.909090908),
 (19,47,250000.0),
 (29,67,291204.35816),
 (29,68,15006018.640000006),
 (30,69,233000.0),
 (31,70,10765208.0),
 (47,95,59331889.0),
 (56,105,0.0),
 (73,125,1020257.6289037172),
 (75,127,673193.591406399),
 (79,131,535304.0),
 (100,168,9615.0),
 (100,169,29756289.79),
 (102,172,822.0),
 (102,173,2135671.56),
 (104,175,-369.0),
 (104,176,-1020257.6289037172),
 (1013,181,27805.0),
 (1013,182,26182571.59),
 (1015,185,1768.0),
 (1015,186,981838.53),
 (1017,188,-962.6666666666666),
 (1017,189,-673193.591406399),
 (1019,194,4241.0),
 (1019,195,5310191.89110922),
 (1021,205,756.0),
 (1021,206,1807377.3620000002);

-- 1) TrnBudgetMonth (one per item+row_r)
MERGE TrnBudgetMonth AS t
USING (SELECT item_id,row_r FROM @seed) AS s
  ON t.budget_item_id=s.item_id AND t.budget_item_row_r=s.row_r
 AND t.budget_year=@yr AND t.budget_month_no=@mo AND t.budget_month_isactive=1
WHEN NOT MATCHED THEN
  INSERT (budget_year,budget_month_no,budget_item_id,budget_item_row_r,budget_month_isfrozen,budget_month_isactive,created_by,created_date)
  VALUES (@yr,@mo,s.item_id,s.row_r,0,1,@by,@now);

-- 2) TrnBudgetWeek (week 1 per month row)
MERGE TrnBudgetWeek AS t
USING (
  SELECT m.budget_month_id
  FROM TrnBudgetMonth m JOIN @seed s ON m.budget_item_id=s.item_id AND m.budget_item_row_r=s.row_r
  WHERE m.budget_year=@yr AND m.budget_month_no=@mo AND m.budget_month_isactive=1
) AS s
  ON t.budget_month_id=s.budget_month_id AND t.budget_week_no=@wk AND t.budget_week_isactive=1
WHEN NOT MATCHED THEN
  INSERT (budget_month_id,budget_week_no,budget_week_isfrozen,budget_week_isactive,created_by,created_date)
  VALUES (s.budget_month_id,@wk,0,1,@by,@now);

-- 3) TrnBudgetWeekVersion (current version = Excel plan)
MERGE TrnBudgetWeekVersion AS t
USING (
  SELECT w.budget_week_id, s.pln
  FROM TrnBudgetWeek w
  JOIN TrnBudgetMonth m ON w.budget_month_id=m.budget_month_id
  JOIN @seed s ON m.budget_item_id=s.item_id AND m.budget_item_row_r=s.row_r
  WHERE m.budget_year=@yr AND m.budget_month_no=@mo AND m.budget_month_isactive=1
    AND w.budget_week_no=@wk AND w.budget_week_isactive=1
) AS s
  ON t.budget_week_id=s.budget_week_id AND t.budget_week_version_iscurrent=1
WHEN MATCHED THEN
  UPDATE SET budget_week_version_plan=s.pln, modified_by=@by, modified_date=@now
WHEN NOT MATCHED THEN
  INSERT (budget_week_id,budget_week_version_no,budget_week_version_type,budget_week_version_plan,budget_week_version_iscurrent,created_by,created_date)
  VALUES (s.budget_week_id,1,N'Initial',s.pln,1,@by,@now);

-- 4) Re-sync month version = SUM of the month's current week versions (mirrors SavePdPlan)
;WITH wk AS (
  SELECT w.budget_month_id, SUM(ISNULL(v.budget_week_version_plan,0)) AS s
  FROM TrnBudgetWeek w
  JOIN TrnBudgetWeekVersion v ON v.budget_week_id=w.budget_week_id AND v.budget_week_version_iscurrent=1
  WHERE w.budget_week_isactive=1
    AND w.budget_month_id IN (
      SELECT m.budget_month_id FROM TrnBudgetMonth m JOIN @seed s ON m.budget_item_id=s.item_id AND m.budget_item_row_r=s.row_r
      WHERE m.budget_year=@yr AND m.budget_month_no=@mo AND m.budget_month_isactive=1)
  GROUP BY w.budget_month_id
)
MERGE TrnBudgetMonthVersion AS t
USING wk AS s ON t.budget_month_id=s.budget_month_id AND t.budget_month_version_iscurrent=1
WHEN MATCHED THEN
  UPDATE SET budget_month_version_plan=s.s, modified_by=@by, modified_date=@now
WHEN NOT MATCHED THEN
  INSERT (budget_month_id,budget_month_version_no,budget_month_version_type,budget_month_version_plan,budget_month_version_iscurrent,created_by,created_date)
  VALUES (s.budget_month_id,1,N'Initial',s.s,1,@by,@now);

COMMIT;
PRINT 'Seeded 39 Week-1 input cells for Jun 2026.';
