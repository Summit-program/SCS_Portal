using SCS_Portal.Services.Odoo;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace SCS_Portal.Services.BudgetControl.GlAccount
{
    public partial class GlAccountService
    {
        public async Task<(string? name, string? nameTh)> GetAccountNameAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return (null, null);

            var cacheKey = GlAccountNameCacheKey(code);
            if (_cache.TryGetValue<(string? name, string? nameTh)>(cacheKey, out var cached))
                return cached;

            JsonElement result;
            try
            {
                var odoo = await GetAuthenticatedClientAsync();
                result = await odoo.SearchReadAsync(
                    model  : "account.account",
                    domain : new object[] { new object[] { "code", "=", code } },
                    fields : new[] { "code", "name", "x_studio_description" }
                );
            }
            catch (Exception ex) when (IsWorthRetry(ex))
            {
                // Session may have expired on Odoo's side — retry with a fresh session
                var odoo = await GetAuthenticatedClientAsync(invalidateCache: true);
                result = await odoo.SearchReadAsync(
                    model  : "account.account",
                    domain : new object[] { new object[] { "code", "=", code } },
                    fields : new[] { "code", "name", "x_studio_description" }
                );
            }

            (string? name, string? nameTh) value;
            if (result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
            {
                value = (null, null);
            }
            else
            {
                var record = result[0];
                var name   = OdooRpcClient.Str(record, "name");
                var nameTh = OdooRpcClient.Str(record, "x_studio_description");
                value = (
                    string.IsNullOrEmpty(name)   ? null : name,
                    string.IsNullOrEmpty(nameTh) ? null : nameTh
                );
            }

            _cache.Set(cacheKey, value, TimeSpan.FromHours(24));
            return value;
        }
    }
}
