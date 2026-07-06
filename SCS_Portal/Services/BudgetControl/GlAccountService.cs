using SCS_Portal.Services.Odoo;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace SCS_Portal.Services.BudgetControl
{
    public class GlAccountService : IGlAccountService
    {
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _memoryCache;

        private static readonly TimeSpan AccountNameCacheDuration = TimeSpan.FromHours(6);
        private static readonly TimeSpan AccountNameFallbackCacheDuration = TimeSpan.FromHours(1);
        public GlAccountService(
            IConfiguration config, IHttpClientFactory httpClientFactory, IMemoryCache memoryCache)
        {
            _config = config;
            _httpClientFactory = httpClientFactory;
            _memoryCache = memoryCache;
        }

        public async Task<(string? name, string? nameTh)> GetAccountNameAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return (null, null);

            var dict = await GetAccountNamesAsync(new[] { code });

            return dict.TryGetValue(code, out var value)
                ? value
                : (null, null);
        }

        public async Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(IEnumerable<string> codes)
        {
            var result = new Dictionary<string, (string? name, string? nameTh)>();

            var codeList = codes
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct()
                .ToList();

            if (codeList.Count == 0)
                return result;

            var missingCodes = new List<string>();

            foreach (var code in codeList)
            {
                var cacheKey = BuildAccountNameCacheKey(code);

                if (_memoryCache.TryGetValue(cacheKey, out (string? name, string? nameTh) cached))
                {
                    result[code] = cached;
                }
                else
                {
                    missingCodes.Add(code);
                }
            }

            if (missingCodes.Count == 0)
                return result;

            var odooResult = await GetAccountNamesFromOdooAsync(missingCodes);

            foreach (var item in odooResult)
            {
                var code = item.Key;
                var name = item.Value.name;
                var nameTh = item.Value.nameTh;

                var value = (name, nameTh);

                _memoryCache.Set(BuildAccountNameCacheKey(code), value, AccountNameCacheDuration);

                result[code] = value;
            }
            foreach (var code in missingCodes)
            {
                if (!result.ContainsKey(code))
                {
                    var value = ((string?)code, (string?)null);
                    _memoryCache.Set(BuildAccountNameCacheKey(code), value, AccountNameFallbackCacheDuration);
                    result[code] = value;
                }
            }

            return result;
        }

        private async Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesFromOdooAsync(List<string> codes)
        {
            var result = new Dictionary<string, (string? name, string? nameTh)>();
            if (codes.Count == 0)
                return result;

            var odoo = BuildOdooClient();
            await odoo.AuthenticateAsync(
                _config["Odoo:Db"] ?? throw new InvalidOperationException("Odoo:Db not configured"), _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"), _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured"));

            var records = await odoo.SearchReadAsync(
                model: "account.account", domain: new object[] {new object[] { "code", "in", codes.ToArray() }}, fields: new[]{ "code", "name", "x_studio_description"} );
            if (records.ValueKind != JsonValueKind.Array)
                return result;
            foreach (var record in records.EnumerateArray())
            {
                var code = OdooRpcClient.Str(record, "code");
                var name = OdooRpcClient.Str(record, "name");
                var nameTh = OdooRpcClient.Str(record, "x_studio_description");
                if (string.IsNullOrWhiteSpace(code))
                    continue;
                result[code] = (
                    string.IsNullOrWhiteSpace(name) ? code : name, string.IsNullOrWhiteSpace(nameTh) ? null : nameTh
                );
            }

            return result;
        }
        private static string BuildAccountNameCacheKey(string code)
        {
            return $"BudgetControl:GlAccountName:{code.Trim()}";
        }

        private OdooRpcClient BuildOdooClient()
        {
            var http = _httpClientFactory.CreateClient("Odoo");
            var baseUrl = _config["Odoo:BaseUrl"] ?? throw new InvalidOperationException("Odoo:BaseUrl not configured");
            return new OdooRpcClient(http, baseUrl);
        }
    }
}   