namespace SCS_Portal.Services.BudgetControl.GlAccount
{
    /// <summary>One GL account group's code range, as Odoo defines it.</summary>
    public class GlAccountGroupRange
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string CodePrefixStart { get; set; } = string.Empty;
        public string CodePrefixEnd { get; set; } = string.Empty;
    }

    /// <summary>
    /// GL account descriptions and group ranges read from Odoo. Kept apart from
    /// <see cref="Gl.IGlService"/> — that one owns the portal's own MasMapGlDept rows, this
    /// one owns an Odoo session, its own named HttpClient and a 24-hour cache.
    /// </summary>
    public interface IGlAccountService
    {
        Task<(string? name, string? nameTh)> GetAccountNameAsync(string code);
        Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(List<string> codes, bool forceRefresh = false);
        Task<List<GlAccountGroupRange>> GetAllAccountGroupRangesAsync(bool forceRefresh = false);
    }
}
