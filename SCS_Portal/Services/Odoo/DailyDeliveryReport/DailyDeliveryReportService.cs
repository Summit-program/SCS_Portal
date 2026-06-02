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
