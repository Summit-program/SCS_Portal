namespace SCS_Portal.Services.BudgetControl.DeptScope
{
    /// <summary>
    /// The question every Budget Control screen asks before it shows anything: which department
    /// does this person's data belong to.
    /// </summary>
    /// <remarks>
    /// Its own service rather than a method on one of the feature services, because Expenses,
    /// PD Plan and the module-wide history modal all need the same answer — and a feature
    /// service owning it would make the other features depend on that feature.
    /// Note this resolves DATA SCOPE only. Whether someone may act on that data comes from the
    /// permission codes in <see cref="BudgetPermissionCodes"/>, which the controllers read.
    /// </remarks>
    public interface IBudgetScopeService
    {
        /// <summary>
        /// The person's Budget Control department, after the CT→TP / TL→EN / QC→QA
        /// consolidations. All three values are null when the person has no active Tiger record.
        /// </summary>
        Task<(string? DeptCode, string? DeptName, string? DeptNameE)> GetPersonDeptCodeAsync(string employeeId);
    }
}
