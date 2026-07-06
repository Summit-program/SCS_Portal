namespace SCS_Portal.Services.BudgetControl
{
    // Menu-item permission codes for the Budget Control module (MasMenuItem.menu_item_permission_code).
    // Kept local to this module — do not add BudgetControl entries to the shared AppConstants.cs.
    public static class BudgetPermissionCodes
    {
        public const string Summary      = "budget.summary";
        public const string AccountSetup = "budget.account-code";
        public const string OtPlan       = "budget.ot-plan";
        public const string OtDashboard  = "budget.ot-dashboard";
    }
}
