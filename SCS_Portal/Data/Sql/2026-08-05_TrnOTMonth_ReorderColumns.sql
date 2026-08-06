-- Reorder two columns on dbo.TrnOTMonth (cosmetic — column order is not used by EF, which
-- binds by name; this only tidies the physical layout in SSMS):
--   * ot_month_avg_man        → moved to sit BEFORE ot_month_actual_man (in front of the Actual block)
--   * ot_month_remark_compare → moved to sit right AFTER ot_month_remark
-- SQL Server cannot reorder columns in place, so this is the SSMS-designer rebuild pattern:
-- drop the two incoming FKs, build a new table in the wanted order, copy all rows preserving
-- the IDENTITY values, swap names, then recreate the PK and both FKs. Whole thing runs in one
-- transaction so a failure rolls back to the original table untouched.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
GO

BEGIN TRANSACTION;

-- 1. Drop the FKs that point at TrnOTMonth (both NO ACTION, currently trusted).
ALTER TABLE dbo.TrnOTMonthVersion DROP CONSTRAINT FK_TrnOTMonthVersion_TrnOTMonth;
ALTER TABLE dbo.TrnOTWeek          DROP CONSTRAINT FK_TrnOTWeek_TrnOTMonth;

-- 2. New table in the desired column order.
CREATE TABLE dbo.Tmp_TrnOTMonth
(
    ot_month_id                   int IDENTITY(1,1) NOT NULL,
    ot_month_budget_year          int NULL,
    ot_month_budget_month         int NULL,
    dept_cmb2code                 varchar(20) NOT NULL,
    ot_month_plan_man             int NULL,
    ot_month_plan_manplan         int NULL,
    ot_month_plan_hours           decimal(18,4) NULL,
    ot_month_plan_amount          decimal(18,4) NULL,
    ot_month_avg_man              decimal(18,4) NULL,   -- moved: now before the Actual block
    ot_month_actual_man           int NULL,
    ot_month_actual_hours         decimal(18,4) NULL,
    ot_month_actual_amount        decimal(18,4) NULL,
    ot_month_actual_freeze_hours  decimal(18,4) NULL,
    ot_month_actual_freeze_amount decimal(18,4) NULL,
    ot_month_remark               nvarchar(255) NULL,
    ot_month_remark_compare       nvarchar(255) NULL,   -- moved: now right after ot_month_remark
    ot_month_isfrozen             bit NULL,
    ot_month_frozenby             nvarchar(150) NULL,
    ot_month_frozendate           datetime2(7) NULL,
    ot_month_isactive             bit NULL,
    created_by                    nvarchar(150) NULL,
    created_date                  datetime2(7) NULL,
    modified_by                   nvarchar(150) NULL,
    modified_date                 datetime2(7) NULL
);

-- 3. Copy every row, keeping the original IDENTITY (ot_month_id) so the child FKs still line up.
SET IDENTITY_INSERT dbo.Tmp_TrnOTMonth ON;

INSERT INTO dbo.Tmp_TrnOTMonth
(
    ot_month_id, ot_month_budget_year, ot_month_budget_month, dept_cmb2code,
    ot_month_plan_man, ot_month_plan_manplan, ot_month_plan_hours, ot_month_plan_amount,
    ot_month_avg_man, ot_month_actual_man, ot_month_actual_hours, ot_month_actual_amount,
    ot_month_actual_freeze_hours, ot_month_actual_freeze_amount,
    ot_month_remark, ot_month_remark_compare,
    ot_month_isfrozen, ot_month_frozenby, ot_month_frozendate, ot_month_isactive,
    created_by, created_date, modified_by, modified_date
)
SELECT
    ot_month_id, ot_month_budget_year, ot_month_budget_month, dept_cmb2code,
    ot_month_plan_man, ot_month_plan_manplan, ot_month_plan_hours, ot_month_plan_amount,
    ot_month_avg_man, ot_month_actual_man, ot_month_actual_hours, ot_month_actual_amount,
    ot_month_actual_freeze_hours, ot_month_actual_freeze_amount,
    ot_month_remark, ot_month_remark_compare,
    ot_month_isfrozen, ot_month_frozenby, ot_month_frozendate, ot_month_isactive,
    created_by, created_date, modified_by, modified_date
FROM dbo.TrnOTMonth;

SET IDENTITY_INSERT dbo.Tmp_TrnOTMonth OFF;

-- 4. Swap old → new.
DROP TABLE dbo.TrnOTMonth;
EXEC sp_rename N'dbo.Tmp_TrnOTMonth', N'TrnOTMonth';

-- 5. Recreate the clustered PK.
ALTER TABLE dbo.TrnOTMonth
    ADD CONSTRAINT PK_TrnOTMonth PRIMARY KEY CLUSTERED (ot_month_id);

-- 6. Recreate the FKs (WITH CHECK so they come back trusted, matching the originals).
ALTER TABLE dbo.TrnOTMonthVersion WITH CHECK
    ADD CONSTRAINT FK_TrnOTMonthVersion_TrnOTMonth
    FOREIGN KEY (ot_month_id) REFERENCES dbo.TrnOTMonth (ot_month_id);

ALTER TABLE dbo.TrnOTWeek WITH CHECK
    ADD CONSTRAINT FK_TrnOTWeek_TrnOTMonth
    FOREIGN KEY (ot_month_id) REFERENCES dbo.TrnOTMonth (ot_month_id);

COMMIT TRANSACTION;
GO
