namespace SCS_Portal.Models.BudgetControl
{
    public class BudgetItemManagementModel
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
    }
    public class BudgetCategoryManagementModel
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        public List<BudgetItemManagementModel> Items { get; set; } = new();
    }
    public class SaveBudgetItemSettingsRow
    {
        public int ItemId { get; set; }
        public bool IsActive { get; set; }
    }

    public class SaveBudgetCategorySettingsRow
    {
        public int CategoryId { get; set; }
        public bool IsActive { get; set; }

        public List<SaveBudgetItemSettingsRow> Items { get; set; } = new();
    }


    public class SaveBudgetCategorySettingsRequest
    {
        public List<SaveBudgetCategorySettingsRow> Categories { get; set; } = new();
    }


}
