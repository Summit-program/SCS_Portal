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

        /// <summary>
        /// Edit any department's PD Plan (Plan and Actual), bypassing the per-category and
        /// per-item edit-department assignment. Intended for the SystemAdmin role so support
        /// can correct data. Deliberately does NOT grant freeze/unfreeze — that stays on
        /// AFAuth, so a closed month cannot be reopened from here.
        /// </summary>
        public const string PdPlanEditAll = "BudgetControl.PdAll";
    }
}
