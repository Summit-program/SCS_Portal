namespace SCS_Portal.Services.BudgetControl
{
    // Permission codes for the Budget Control module. Kept local to this module — do not add
    // BudgetControl entries to the shared AppConstants.cs.
    public static class BudgetPermissionCodes
    {
        /// <summary>
        /// Accounting authority inside Budget Control: freeze/unfreeze, Odoo sync, GL and
        /// category maintenance, cross-department views, and corrections on a frozen month.
        /// Granted through Manage Permissions / Department / Person overrides — controllers
        /// read it with HasPermission() and hand the result down to the service layer.
        /// </summary>
        public const string AFAuth       = "BudgetControl.AFAuth";
    }
}
