using SCS_Portal.Services.Odoo;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl
{
    public interface IGlAccountService
    {
        Task<(string? name, string? nameTh)> GetAccountNameAsync(string code);
        Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(List<string> codes, bool forceRefresh = false);
    }

    public class GlAccountService : IGlAccountService
    {
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        public GlAccountService(IConfiguration config, IHttpClientFactory httpClientFactory, IMemoryCache cache)
        {
            _config            = config;
            _httpClientFactory = httpClientFactory;
            _cache             = cache;
        }

        public async Task<(string? name, string? nameTh)> GetAccountNameAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return (null, null);

            var cacheKey = $"GlAccountName_{code}";
            return await _cache.GetOrCreateAsync(cacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);

                var odoo = BuildClient();
                await odoo.AuthenticateAsync(
                    _config["Odoo:Db"]       ?? throw new InvalidOperationException("Odoo:Db not configured"),
                    _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"),
                    _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured")
                );

                var result = await odoo.SearchReadAsync(
                    model  : "account.account",
                    domain : new object[] { new object[] { "code", "=", code } },
                    fields : new[] { "code", "name", "x_studio_description" }
                );

                // result is a JsonElement array
                if (result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                    return (null, null);

                var record = result[0];
                var name   = OdooRpcClient.Str(record, "name");
                var nameTh = OdooRpcClient.Str(record, "x_studio_description");

                return (
                    string.IsNullOrEmpty(name)   ? null : name,
                    string.IsNullOrEmpty(nameTh) ? null : nameTh
                );
            });
        }

        public async Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(List<string> codes, bool forceRefresh = false)
        {
            var results = new Dictionary<string, (string? name, string? nameTh)>(StringComparer.OrdinalIgnoreCase);
            if (codes == null || codes.Count == 0) return results;

            var distinctCodes = codes.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
            var missingCodes = new List<string>();

            foreach (var code in distinctCodes)
            {
                var cacheKey = $"GlAccountName_{code}";
                if (!forceRefresh && _cache.TryGetValue<(string? name, string? nameTh)>(cacheKey, out var tuple))
                {
                    results[code] = tuple;
                }
                else
                {
                    missingCodes.Add(code);
                }
            }

            if (missingCodes.Count > 0)
            {
                try
                {
                    var odoo = BuildClient();
                    await odoo.AuthenticateAsync(
                        _config["Odoo:Db"]       ?? throw new InvalidOperationException("Odoo:Db not configured"),
                        _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"),
                        _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured")
                    );

                    var result = await odoo.SearchReadAsync(
                        model  : "account.account",
                        domain : new object[] { new object[] { "code", "in", missingCodes.ToArray() } },
                        fields : new[] { "code", "name", "x_studio_description" }
                    );

                    var retrieved = new Dictionary<string, (string? name, string? nameTh)>(StringComparer.OrdinalIgnoreCase);
                    if (result.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var record in result.EnumerateArray())
                        {
                            var recCode = OdooRpcClient.Str(record, "code");
                            var name    = OdooRpcClient.Str(record, "name");
                            var nameTh  = OdooRpcClient.Str(record, "x_studio_description");

                            if (!string.IsNullOrEmpty(recCode))
                            {
                                var tuple = (
                                    string.IsNullOrEmpty(name)   ? null : name,
                                    string.IsNullOrEmpty(nameTh) ? null : nameTh
                                );

                                var cacheKey = $"GlAccountName_{recCode}";
                                _cache.Set(cacheKey, tuple, TimeSpan.FromHours(24));
                                retrieved[recCode] = tuple;
                            }
                        }
                    }

                    foreach (var code in missingCodes)
                    {
                        if (retrieved.TryGetValue(code, out var tuple))
                        {
                            results[code] = tuple;
                        }
                        else
                        {
                            var emptyTuple = ((string?)null, (string?)null);
                            var cacheKey = $"GlAccountName_{code}";
                            _cache.Set(cacheKey, emptyTuple, TimeSpan.FromHours(24));
                            results[code] = emptyTuple;
                        }
                    }
                }
                catch
                {
                    // Fallback to prevent crash
                }
            }

            return results;
        }

        private OdooRpcClient BuildClient()
        {
            var http = _httpClientFactory.CreateClient("Odoo");
            var baseUrl = _config["Odoo:BaseUrl"] ?? throw new InvalidOperationException("Odoo:BaseUrl not configured");
            return new OdooRpcClient(http, baseUrl);
        }
    }
}
