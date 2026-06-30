using System.Text;
using System.Text.Json;

namespace SCS_Portal.Services.Odoo
{
    public class OdooRpcClient
    {
        private readonly HttpClient _client;
        private readonly string _baseUrl;
        public string? SessionId { get; private set; }

        public OdooRpcClient(HttpClient client, string baseUrl)
        {
            _client = client;
            _baseUrl = baseUrl;
        }

        public async Task AuthenticateAsync(string db, string login, string password)
        {
            var root = await PostRpcAsync($"{_baseUrl}/web/session/authenticate",
                new
                {
                    jsonrpc = "2.0",
                    method = "call",
                    id = 1,
                    @params = new { db, login, password }
                });
            var result = root.GetProperty("result");
            if (!result.TryGetProperty("uid", out var uid) || uid.ValueKind == JsonValueKind.Null)
                throw new InvalidOperationException("Odoo authentication failed.");
            SessionId = result.TryGetProperty("session_id", out var si) && si.ValueKind == JsonValueKind.String
                ? si.GetString() : null;
        }

        public Task<JsonElement> SearchReadAsync(string model, object?[] domain, string[] fields)
            => CallKwAsync(new
            {
                jsonrpc = "2.0",
                method = "call",
                id = 1,
                @params = new
                {
                    model,
                    method = "search_read",
                    args = new object[] { domain },
                    kwargs = new { fields, limit = 0 }
                }
            });

        // Creates one record and returns the new id (JSON number).
        public Task<JsonElement> CreateAsync(string model, IDictionary<string, object?> values)
            => CallKwAsync(BuildCreateRequest(model, values));

        // The exact JSON-RPC envelope CreateAsync POSTs to /web/dataset/call_kw. Exposed so callers (e.g. the
        // employee-sync preview) can surface the literal request without sending it.
        public static object BuildCreateRequest(string model, IDictionary<string, object?> values)
            => new
            {
                jsonrpc = "2.0",
                method = "call",
                id = 1,
                @params = new
                {
                    model,
                    method = "create",
                    args = new object[] { values },
                    kwargs = new { }
                }
            };

        // Writes values onto existing records (e.g. archive = { ["active"] = false }). Returns true.
        public Task<JsonElement> WriteAsync(string model, IEnumerable<int> ids, IDictionary<string, object?> values)
            => CallKwAsync(new
            {
                jsonrpc = "2.0",
                method = "call",
                id = 1,
                @params = new
                {
                    model,
                    method = "write",
                    args = new object[] { ids.ToArray(), values },
                    kwargs = new { }
                }
            });

        public Task<JsonElement> ReadGroupAsync(string model, object?[] domain, string[] fields, string[] groupby)
            => CallKwAsync(new
            {
                jsonrpc = "2.0",
                method = "call",
                id = 1,
                @params = new
                {
                    model,
                    method = "read_group",
                    args = new object[] { domain },
                    kwargs = new { fields, groupby, lazy = false }
                }
            });

        private async Task<JsonElement> CallKwAsync(object body)
        {
            var root = await PostRpcAsync($"{_baseUrl}/web/dataset/call_kw", body, SessionId);
            return root.GetProperty("result");
        }

        private async Task<JsonElement> PostRpcAsync(string url, object body, string? sessionId = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            if (sessionId != null) req.Headers.TryAddWithoutValidation("X-Openerp-Session-Id", sessionId);
            using var resp = await _client.SendAsync(req);
            var text = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                var msg = err.TryGetProperty("data", out var d) && d.TryGetProperty("message", out var m)
                    ? m.GetString()
                    : err.TryGetProperty("message", out var em) ? em.GetString() : "Odoo JSON-RPC error";
                throw new InvalidOperationException(msg ?? "Odoo JSON-RPC error");
            }
            return doc.RootElement.Clone();
        }

        // ── Shared helpers ────────────────────────────────────────────────────

        public static string Str(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() ?? "" : "";

        public static string Date(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (DateTime.TryParse(s, out var dt)) return dt.AddHours(7).ToString("yyyy-MM-dd");
            return s.Length >= 10 ? s[..10] : s;
        }

        public static string UtcStart(string localDate)
            => DateTime.Parse(localDate).AddHours(-7).ToString("yyyy-MM-dd HH:mm:ss");

        public static string UtcEnd(string localDate)
            => DateTime.Parse(localDate).Date.AddDays(1).AddHours(-7).AddSeconds(-1).ToString("yyyy-MM-dd HH:mm:ss");

        // Strips the "[REF] " prefix from Odoo many2one display names, e.g. "[FG-0000379] 94223-80600" → "94223-80600"
        public static string StripOdooRef(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return displayName;
            var idx = displayName.IndexOf("] ");
            return idx >= 0 ? displayName[(idx + 2)..] : displayName;
        }
    }
}
