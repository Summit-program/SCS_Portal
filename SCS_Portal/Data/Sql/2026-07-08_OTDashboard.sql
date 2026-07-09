/* ============================================================================
   OTDashboard — widen OT Hours + Amount to decimal(18,4)
   Run once against the S1Digitalize database BEFORE deploying the matching code.
   Only the Hours and Amount columns become decimal(18,4). Man / Man-Plan-OT stay
   INT (headcount) — the C# models map them as int, so those columns are NOT touched.
   Week date ranges live on TrnOTWeek.ot_week_start_date/end_date — there is no
   separate config table. Until this runs, every OT save/read on the widened columns
   will fail on a type mismatch.
   ============================================================================ */

SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* ── Widen OT Hours + Amount columns to decimal(18,4) ──────────────────────────
      Hours were INT; Amount was decimal(9,2). Both become decimal(18,4) so the UI
      can accept 4 decimal places and totals can sum the true values.
      Man / Man-Plan-OT are intentionally NOT listed — they stay INT (headcount). */
DECLARE @cols TABLE (tbl SYSNAME, col SYSNAME);

INSERT INTO @cols (tbl, col) VALUES
    -- TrnOTMonth
    ('TrnOTMonth',        'ot_month_plan_hours'),
    ('TrnOTMonth',        'ot_month_plan_amount'),
    ('TrnOTMonth',        'ot_month_actual_hours'),
    ('TrnOTMonth',        'ot_month_actual_amount'),
    ('TrnOTMonth',        'ot_month_actual_freeze_hours'),
    ('TrnOTMonth',        'ot_month_actual_freeze_amount'),
    -- TrnOTWeek
    ('TrnOTWeek',         'ot_week_plan_hours'),
    ('TrnOTWeek',         'ot_week_plan_amount'),
    ('TrnOTWeek',         'ot_week_actual_hours'),
    ('TrnOTWeek',         'ot_week_actual_amount'),
    -- TrnOTMonthVersion
    ('TrnOTMonthVersion', 'ot_month_version_plan_hours'),
    ('TrnOTMonthVersion', 'ot_month_version_plan_amount'),
    -- TrnOTWeekVersion
    ('TrnOTWeekVersion',  'ot_week_version_plan_hours'),
    ('TrnOTWeekVersion',  'ot_week_version_plan_amount');

DECLARE @tbl SYSNAME, @col SYSNAME, @sql NVARCHAR(MAX);
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT tbl, col FROM @cols;
OPEN cur;
FETCH NEXT FROM cur INTO @tbl, @col;

WHILE @@FETCH_STATUS = 0
BEGIN
    IF EXISTS (
        SELECT 1
        FROM sys.columns c
        JOIN sys.types  t ON t.user_type_id = c.user_type_id
        WHERE c.object_id = OBJECT_ID(N'dbo.' + @tbl)
          AND c.name = @col
          AND NOT (t.name = 'decimal' AND c.precision = 18 AND c.scale = 4)
    )
    BEGIN
        SET @sql = N'ALTER TABLE dbo.' + QUOTENAME(@tbl)
                 + N' ALTER COLUMN ' + QUOTENAME(@col) + N' DECIMAL(18,4) NULL;';
        EXEC sp_executesql @sql;
    END

    FETCH NEXT FROM cur INTO @tbl, @col;
END

CLOSE cur;
DEALLOCATE cur;

COMMIT TRANSACTION;
GO
