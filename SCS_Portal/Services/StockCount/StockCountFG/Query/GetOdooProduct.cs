using System.Text.Json;
using SCS_Portal.Services.Odoo;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public partial class StockCountFGService
    {
        public async Task<(bool success, string? partName, string message)> GetOdooProductAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return (false, null, "Code is required.");
            try
            {
                var rpc = new OdooRpcClient(_httpClientFactory.CreateClient("Odoo"), _config["Odoo:BaseUrl"]!);
                await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);

                var records = await rpc.SearchReadAsync("product.template",
                    new object?[] {
                        new object?[] { "default_code", "=", code },
                        new object?[] { "scs_type", "=", "main_part" }
                    },
                    new[] { "name" });

                if (!records.EnumerateArray().Any())
                    return (false, null, "No matching product found.");

                return (true, records.EnumerateArray().First().GetProperty("name").GetString(), "");
            }
            catch (Exception ex)
            {
                return (false, null, ex.Message);
            }
        }

        private async Task<Dictionary<string, string>> BatchFetchPartNamesAsync(List<string> codes)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (codes.Count == 0) return result;
            try
            {
                var rpc = new OdooRpcClient(_httpClientFactory.CreateClient("Odoo"), _config["Odoo:BaseUrl"]!);
                await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);

                var records = await rpc.SearchReadAsync("product.template",
                    new object?[] {
                        new object?[] { "default_code", "in", codes.ToArray() },
                        new object?[] { "scs_type", "=", "main_part" }
                    },
                    new[] { "name", "default_code" });

                foreach (var rec in records.EnumerateArray())
                {
                    var recCode = rec.TryGetProperty("default_code", out var dc) && dc.ValueKind == JsonValueKind.String ? dc.GetString() : null;
                    var name    = rec.TryGetProperty("name",         out var nm) && nm.ValueKind == JsonValueKind.String ? nm.GetString() : null;
                    if (recCode != null && name != null) result[recCode] = name;
                }
            }
            catch { }
            return result;
        }
    }
}
