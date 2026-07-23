/*
   PDPlan category ownership: Sale Forecast is editable by the normalized MK department.
   DeptCodeHelper.Strip("11MK01") produces "MK".
*/
IF COL_LENGTH('MasBudgetCategory', 'budget_category_edit_dept_code') IS NULL
BEGIN
    ALTER TABLE MasBudgetCategory
        ADD budget_category_edit_dept_code nvarchar(20) NULL;
END;

UPDATE MasBudgetCategory
SET budget_category_edit_dept_code = N'MK'
WHERE budget_category_id = 1
  AND budget_category_name LIKE N'%Sale Forecast%';

/*
   PDPlan item ownership is many-to-many: one item can be edited by multiple
   normalized department codes. The old MasBudgetItem single-owner column is
   intentionally not dropped, so an already-applied deployment can be rewound.
*/
IF OBJECT_ID(N'dbo.MasBudgetItemEditDept', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MasBudgetItemEditDept
    (
        budget_item_edit_dept_id int IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_MasBudgetItemEditDept PRIMARY KEY,
        budget_item_id int NOT NULL,
        budget_item_edit_dept_code nvarchar(20) NOT NULL,
        budget_item_edit_dept_isactive bit NOT NULL
            CONSTRAINT DF_MasBudgetItemEditDept_IsActive DEFAULT (1),
        created_by nvarchar(100) NULL,
        created_date datetime2 NOT NULL
            CONSTRAINT DF_MasBudgetItemEditDept_CreatedDate DEFAULT (SYSDATETIME()),
        modified_by nvarchar(100) NULL,
        modified_date datetime2 NULL
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UX_MasBudgetItemEditDept_Item_Dept'
      AND object_id = OBJECT_ID(N'dbo.MasBudgetItemEditDept')
)
BEGIN
    CREATE UNIQUE INDEX UX_MasBudgetItemEditDept_Item_Dept
        ON dbo.MasBudgetItemEditDept (budget_item_id, budget_item_edit_dept_code);
END;

INSERT INTO dbo.MasBudgetItemEditDept
(
    budget_item_id,
    budget_item_edit_dept_code,
    budget_item_edit_dept_isactive,
    created_by,
    created_date
)
SELECT
    i.budget_item_id,
    seed.dept_code,
    1,
    SYSTEM_USER,
    GETDATE()
FROM
(
    VALUES
        (N'3.1 PD-Plan (FM)', N'FM'),
        (N'3.2 PD-Plan (EN)', N'EN'),
        (N'3.3 PD-Plan (TP)', N'TP'),
        (N'3.3 PD-Plan (TP)', N'CT'),
        (N'3.4 PD-Plan (CT)', N'TP'),
        (N'3.4 PD-Plan (CT)', N'CT'),
        (N'3.5 PD-Plan (FI)', N'FI')
) AS seed(item_name, dept_code)
INNER JOIN dbo.MasBudgetItem i
    ON i.budget_category_id = 3
   AND i.budget_item_name = seed.item_name
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.MasBudgetItemEditDept existing
    WHERE existing.budget_item_id = i.budget_item_id
      AND existing.budget_item_edit_dept_code = seed.dept_code
);
