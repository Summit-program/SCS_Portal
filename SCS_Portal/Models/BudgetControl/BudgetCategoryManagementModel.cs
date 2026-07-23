namespace SCS_Portal.Models.BudgetControl
{
    public class BudgetItemManagementModel
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        public List<string> EditDeptCodes { get; set; } = new();

        // First sheet row (PdPlanRow.R) this item anchors — lets the editor disambiguate items
        // that intentionally share a display name (e.g. multiple "Total" rows).
        public int? AnchorR { get; set; }

        // This item's worksheet row(s) — parsed from MasBudgetItem.budget_item_rows. The editor
        // only lets Unit be changed per row; Kind/Color/Indent/R round-trip back on save
        // unchanged so a rename/unit tweak never downgrades a row's worksheet role.
        public List<BudgetItemRowConfig> Rows { get; set; } = new();
    }
    public class BudgetCategoryManagementModel
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        public string? EditDeptCode { get; set; }
        public List<BudgetItemManagementModel> Items { get; set; } = new();
    }
    public class SaveBudgetItemSettingsRow
    {
        public int ItemId { get; set; }
        public bool IsActive { get; set; }
        public List<string> EditDeptCodes { get; set; } = new();
    }

    public class SaveBudgetCategorySettingsRow
    {
        public int CategoryId { get; set; }
        public bool IsActive { get; set; }
        public string? EditDeptCode { get; set; }

        public List<SaveBudgetItemSettingsRow> Items { get; set; } = new();
    }


    public class SaveBudgetCategorySettingsRequest
    {
        public List<SaveBudgetCategorySettingsRow> Categories { get; set; } = new();
    }


}
