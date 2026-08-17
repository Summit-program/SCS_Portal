using SCS_Portal.Constants;
using SCS_Portal.Services.Odoo;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace SCS_Portal.Services.BudgetControl.GlAccount
{
    public partial class GlAccountService
    {
        // Every GL group Odoo has, each with its code range (code_prefix_start–code_prefix_end).
        // Callers match a GL account's code against these ranges themselves — an account belongs
        // to whichever group's range contains its code (Odoo's own grouping rule).
        public async Task<List<GlAccountGroupRange>> GetAllAccountGroupRangesAsync(bool forceRefresh = false)
        {
            if (!forceRefresh && _cache.TryGetValue<List<GlAccountGroupRange>>(AppConstants.CacheKeys.BudgetGlAccountGroupRanges, out var cached) && cached != null)
                return cached;

            JsonElement result;
            try
            {
                var odoo = await GetAuthenticatedClientAsync();
                result = await odoo.SearchReadAsync(
                    model  : "account.group",
                    domain : Array.Empty<object>(),
                    fields : new[] { "id", "name", "code_prefix_start", "code_prefix_end" }
                );
            }
            catch (Exception ex) when (IsWorthRetry(ex))
            {
                // Session may have expired on Odoo's side — retry with a fresh session
                var odoo = await GetAuthenticatedClientAsync(invalidateCache: true);
                result = await odoo.SearchReadAsync(
                    model  : "account.group",
                    domain : Array.Empty<object>(),
                    fields : new[] { "id", "name", "code_prefix_start", "code_prefix_end" }
                );
            }

            var ranges = new List<GlAccountGroupRange>();

            if (result.ValueKind == JsonValueKind.Array)
            {
                foreach (var record in result.EnumerateArray())
                {
                    var id = record.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.Number
                        ? idProp.GetInt32()
                        : 0;

                    if (id <= 0) continue;

                    ranges.Add(new GlAccountGroupRange
                    {
                        GroupId = id,
                        GroupName = OdooRpcClient.Str(record, "name"),
                        CodePrefixStart = OdooRpcClient.Str(record, "code_prefix_start"),
                        CodePrefixEnd = OdooRpcClient.Str(record, "code_prefix_end")
                    });
                }
            }

            _cache.Set(AppConstants.CacheKeys.BudgetGlAccountGroupRanges, ranges, TimeSpan.FromHours(24));
            return ranges;
        }
    }
}
