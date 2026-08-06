/*
    Data-only sync script. Activates the AF (Accounting & Finance) department row for the 11
    Depreciation account codes used by Step 17's MoveLineOnlyAccountConfig fix
    (GetExpenseActualPreview.cs) -- these accounts have no cost center in Odoo, so their Actual
    is pulled via account.move.line and fixed to a specific department instead of resolved
    per-line like normal rows.

    Confirmed against the live DB on 2026-07-31: for every one of these 11 codes, exactly one
    department row is active (02AF) and all other department rows are 0 -- this script
    reproduces that same state. Only flips map_gl_dept_isactive on the matched rows; nothing
    else in MasMapGlDept is touched. Safe to re-run.

    Account 78107 (also discussed during Step 17/18's investigation) is deliberately NOT
    included here -- its MasMapGlDept state (all 19 department rows active) doesn't match the
    single-row-per-code pattern these 11 follow, and Step 18 concluded that account's fix was
    unnecessary anyway (the real issue was zero activity that period, not a missing department
    mapping). Left alone rather than guessed at.
*/
SET NOCOUNT ON;

UPDATE dbo.MasMapGlDept
SET map_gl_dept_isactive = 1
WHERE account_code IN ('68001','68002','68003','68004','73001','73002','73003','73004','73005','73006','73100')
  AND dept_cmb2code = '02AF';
