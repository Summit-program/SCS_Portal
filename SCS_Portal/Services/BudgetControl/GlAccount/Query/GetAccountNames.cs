using Microsoft.Extensions.Caching.Memory;

namespace SCS_Portal.Services.BudgetControl.GlAccount
{
    public partial class GlAccountService
    {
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
    }
}
