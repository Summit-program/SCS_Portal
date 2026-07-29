using SCS_Portal.Services.Odoo;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl
{
    public class GlAccountGroupRange
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string CodePrefixStart { get; set; } = string.Empty;
        public string CodePrefixEnd { get; set; } = string.Empty;
    }

    public interface IGlAccountService
    {
        Task<(string? name, string? nameTh)> GetAccountNameAsync(string code);
        Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(List<string> codes, bool forceRefresh = false);
        Task<List<GlAccountGroupRange>> GetAllAccountGroupRangesAsync(bool forceRefresh = false);
    }

    public class GlAccountService : IGlAccountService
    {
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        /// Named HttpClient registered in ServiceExtensions with a 10-second timeout. Separate
        /// from the app-wide "Odoo" client on purpose — these calls block a page render, while
        /// that one carries the sync flows' long invoice queries.
        public const string OdooHttpClientName = "OdooBudgetGl";

        // Cache key for the authenticated Odoo client (session is reused across requests)
        private const string OdooClientCacheKey = "BudgetControl_OdooAuthClient";

        // Cache key format for a single account's name lookup (scoped to this service only)
        private static string GlAccountNameCacheKey(string code) => $"GlAccountName_{code}";

        // Cache key for the full GL group range list (one bulk fetch, not per-account)
        private const string AllAccountGroupRangesCacheKey = "GlAccountGroupRanges_All";

        // Prevents multiple concurrent threads from authenticating simultaneously (double-check locking)
        private static readonly SemaphoreSlim _authLock = new(1, 1);

        // The auth lock only covers logging in. Without a second gate the fetch itself
        // stampedes: on a cold cache, three people opening Summary at once each pulled the
        // whole account list from Odoo and all three waited for their own copy. Holders
        // re-check the cache after acquiring, so latecomers usually find the names already
        // there and make no call at all. Callers wanting different codes do queue behind each
        // other, which the 10-second client timeout keeps bounded.
        private static readonly SemaphoreSlim _namesLock = new(1, 1);

        /// A cancelled request is this client's 10-second timeout firing — HttpClient surfaces
        /// that as TaskCanceledException. Retrying it only makes an already-impatient caller
        /// wait twice as long; the retry exists for an Odoo session that expired server-side,
        /// which shows up as an ordinary RPC failure.
        private static bool IsWorthRetry(Exception ex) => ex is not OperationCanceledException;

        public GlAccountService(IConfiguration config, IHttpClientFactory httpClientFactory, IMemoryCache cache)
        {
            _config            = config;
            _httpClientFactory = httpClientFactory;
            _cache             = cache;
        }

        // ── Session Management ─────────────────────────────────────────────────────
        // Returns a cached, authenticated OdooRpcClient.
        // Avoids re-authenticating (1 HTTP round-trip) on every single request.
        // Session is cached for 50 min; Odoo sessions last ~60 min by default.
        private async Task<OdooRpcClient> GetAuthenticatedClientAsync(bool invalidateCache = false)
        {
            if (invalidateCache)
                _cache.Remove(OdooClientCacheKey);

            // Fast path: return cached client without acquiring the lock
            if (!invalidateCache && _cache.TryGetValue<OdooRpcClient>(OdooClientCacheKey, out var cached) && cached != null)
                return cached;

            await _authLock.WaitAsync();
            try
            {
                // Double-check inside the lock to prevent duplicate auth under concurrent load
                if (!invalidateCache && _cache.TryGetValue<OdooRpcClient>(OdooClientCacheKey, out var cached2) && cached2 != null)
                    return cached2;

                var odoo = BuildClient();
                await odoo.AuthenticateAsync(
                    _config["Odoo:Db"]       ?? throw new InvalidOperationException("Odoo:Db not configured"),
                    _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"),
                    _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured")
                );

                _cache.Set(OdooClientCacheKey, odoo, TimeSpan.FromMinutes(50));
                return odoo;
            }
            finally
            {
                _authLock.Release();
            }
        }

        // ── Public API ────────────────────────────────────────────────────────────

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

        public async Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(List<string> codes, bool forceRefresh = false)
        {
            var results = new Dictionary<string, (string? name, string? nameTh)>(StringComparer.OrdinalIgnoreCase);
            if (codes == null || codes.Count == 0) return results;

            var distinctCodes = codes.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
            var missingCodes  = new List<string>();

            foreach (var code in distinctCodes)
            {
                var cacheKey = GlAccountNameCacheKey(code);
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
                await _namesLock.WaitAsync();
                try
                {
                    // Whoever held the lock may have just fetched exactly these codes — check
                    // again before spending a round trip on them.
                    if (!forceRefresh)
                    {
                        var stillMissing = new List<string>(missingCodes.Count);
                        foreach (var code in missingCodes)
                        {
                            if (_cache.TryGetValue<(string? name, string? nameTh)>(GlAccountNameCacheKey(code), out var tuple))
                                results[code] = tuple;
                            else
                                stillMissing.Add(code);
                        }
                        missingCodes = stillMissing;
                    }

                    if (missingCodes.Count > 0)
                    {
                        try
                        {
                            var odoo = await GetAuthenticatedClientAsync();
                            await FetchAndCacheNamesAsync(odoo, missingCodes, results);
                        }
                        catch (Exception ex) when (IsWorthRetry(ex))
                        {
                            // Session may have expired — retry once with fresh authentication
                            try
                            {
                                var odoo = await GetAuthenticatedClientAsync(invalidateCache: true);
                                await FetchAndCacheNamesAsync(odoo, missingCodes, results);
                            }
                            catch
                            {
                                // Fallback: return partial results to prevent a crash
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            // Timed out. The page renders bare account codes rather than
                            // waiting again — the names arrive on a later load.
                        }
                    }
                }
                finally
                {
                    _namesLock.Release();
                }
            }

            return results;
        }

        // Every GL group Odoo has, each with its code range (code_prefix_start–code_prefix_end).
        // Callers match a GL account's code against these ranges themselves — an account belongs
        // to whichever group's range contains its code (Odoo's own grouping rule).
        public async Task<List<GlAccountGroupRange>> GetAllAccountGroupRangesAsync(bool forceRefresh = false)
        {
            if (!forceRefresh && _cache.TryGetValue<List<GlAccountGroupRange>>(AllAccountGroupRangesCacheKey, out var cached) && cached != null)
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

            _cache.Set(AllAccountGroupRangesCacheKey, ranges, TimeSpan.FromHours(24));
            return ranges;
        }

        // ── Private Helpers ───────────────────────────────────────────────────────

        private async Task FetchAndCacheNamesAsync(
            OdooRpcClient odoo,
            List<string> missingCodes,
            Dictionary<string, (string? name, string? nameTh)> results)
        {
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

                        _cache.Set(GlAccountNameCacheKey(recCode), tuple, TimeSpan.FromHours(24));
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
                    _cache.Set(GlAccountNameCacheKey(code), emptyTuple, TimeSpan.FromHours(24));
                    results[code] = emptyTuple;
                }
            }
        }

        private OdooRpcClient BuildClient()
        {
            var http    = _httpClientFactory.CreateClient(OdooHttpClientName);
            var baseUrl = _config["Odoo:BaseUrl"] ?? throw new InvalidOperationException("Odoo:BaseUrl not configured");
            return new OdooRpcClient(http, baseUrl);
        }
    }
}
