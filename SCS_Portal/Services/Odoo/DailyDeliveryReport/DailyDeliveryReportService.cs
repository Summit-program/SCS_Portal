using System.Text.Json;

namespace SCS_Portal.Services.Odoo.DailyDeliveryReport
{
    public partial class DailyDeliveryReportService : IDailyDeliveryReportService
    {
        private readonly IHttpClientFactory _http;
        private readonly IConfiguration _config;

        public DailyDeliveryReportService(IHttpClientFactory http, IConfiguration config)
        {
            _http = http;
            _config = config;
        }

        private OdooRpcClient CreateRpc()
            => new OdooRpcClient(_http.CreateClient("Odoo"), _config["Odoo:BaseUrl"]!.TrimEnd('/'));

        private static decimal Dec(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : 0m;

        private static string Str(JsonElement el, string key)
            => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

        // The per-warehouse on-hand columns, mapped to their stock.warehouse.code. FG = the whole
        // FG01 (FINISH_GOODS) warehouse for a base part; for a packaging part the row build overrides
        // FG with the part's own on-hand instead (see GetReport).
        private static readonly (string Code, string Column)[] WarehouseColumns =
        {
            ("FM01", "FM"), ("TP01", "TP"), ("CT01", "CT"), ("FI01", "FI"), ("OS01", "OS"), ("FG01", "FG")
        };

        // A "packaging" variant has a "-suffix" with no underscore (e.g. "-C1BNL2000"); the bare base
        // and the in-process / outsource stages ("-I_FM1", "-O_PL1") are not packaging. Used to keep
        // a part's own stages out of the warehouse columns while excluding other packaging variants.
        private static bool IsPackaging(string name)
        {
            var dash = name.IndexOf('-');
            return dash >= 0 && !name[(dash + 1)..].Contains('_');
        }

        // Maps a stock location's display name to its report column via the warehouse-code name
        // prefix — e.g. "FI01/Post-Production" → FI, any "FG01/..." → FG.
        // A "Hold" sub-location ("FG01/Hold", "FI01/Hold", …) is quarantined stock: on site but not
        // available to ship, so it counts toward no column. Matched as a whole path segment, not a
        // substring, so a location like "FG01/Holding Area" would still count.
        private static string ColumnForLocation(string locName)
        {
            var parts = locName.Split('/');
            if (parts.Skip(1).Any(seg => seg.Trim().Equals("Hold", StringComparison.OrdinalIgnoreCase)))
                return "";
            return WarehouseColumns.FirstOrDefault(x => x.Code == parts[0]).Column ?? "";
        }

        // sale.order header fields kept while iterating lines
        private sealed class SoHeader
        {
            public string Name = "";
            public int? PartnerId;
            public string ShipTo = "";
            public string Po = "";
        }
    }
}
