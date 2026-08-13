namespace SCS_Portal.Services.BudgetControl.Shared
{
    /// <summary>
    /// A department as Budget Control shows it — the normalized code plus both display names.
    /// </summary>
    /// <remarks>
    /// Lives here rather than in one feature because every dropdown in the module is filled from
    /// it: GL Management picks a department to map an account to, Expenses scopes its table by
    /// one, PD Plan assigns item ownership by one. DeptNameE falls back to the Thai name — Tiger
    /// leaves the English column blank on many departments.
    /// </remarks>
    public class DeptDto
    {
        public string DeptCode { get; set; } = string.Empty;
        public string DeptName { get; set; } = string.Empty;
        public string DeptNameE { get; set; } = string.Empty;
    }
}
