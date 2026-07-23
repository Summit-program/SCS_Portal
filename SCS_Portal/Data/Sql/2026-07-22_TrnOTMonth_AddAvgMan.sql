-- Excel "Avg.. Man" (Monthly Overview) is an independent figure — it cannot be derived
-- from the weekly rows (e.g. HR Apr'26: every week reports 15 Man, yet Avg Man is 8).
-- It therefore needs its own column instead of the old actualMan/weekCount computation.
IF NOT EXISTS (SELECT 1 FROM sys.columns
               WHERE object_id = OBJECT_ID('dbo.TrnOTMonth')
                 AND name = 'ot_month_avg_man')
BEGIN
    ALTER TABLE dbo.TrnOTMonth ADD ot_month_avg_man DECIMAL(18,4) NULL;
END
GO
