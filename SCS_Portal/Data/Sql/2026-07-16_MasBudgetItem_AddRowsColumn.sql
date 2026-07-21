-- Adds an optional per-item row/unit configuration column to MasBudgetItem.
-- Used only by items created after this change (GetPdPlan.cs's BuildMockSections leftover
-- loop) — the 202 hardcoded worksheet rows are untouched and never read this column.
-- NULL/empty = legacy behaviour (single row, no unit). Populated = JSON array of unit
-- strings, e.g. ["Pcs","Baht","Price/Pcs"], one PdPlanRow per entry.

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'MasBudgetItem') AND name = 'budget_item_rows'
)
    ALTER TABLE MasBudgetItem ADD budget_item_rows NVARCHAR(MAX) NULL;
