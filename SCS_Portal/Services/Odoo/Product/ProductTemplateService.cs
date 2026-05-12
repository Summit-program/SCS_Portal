using System.Text.Json;

namespace SCS_Portal.Services.Odoo.Product
{
    public class ProductTemplateService : IProductTemplateService
    {
        // productIds = product.product IDs (from account.move.line.product_id)
        // Queries product.template via product_variant_ids relation — single API call.
        // Returns: product.product ID → analytic_account name
        // scsProductIds = IDs from account.move.line.scs_part_product (product.template Many2one)
        public async Task<Dictionary<int, (string Boi, string Barcode, string PartType)>> FetchAnalyticAccountsAsync(List<int> productIds, OdooRpcClient rpc)
        {
            if (productIds.Count == 0) return new Dictionary<int, (string, string, string)>();

            var ptJson = await rpc.SearchReadAsync("product.template",
                new object?[] { new object?[] { "id", "in", productIds } },
                new[] { "analytic_account_id", "barcode", "main_part_type_id" });

            var result = new Dictionary<int, (string Boi, string Barcode, string PartType)>();
            foreach (var t in ptJson.EnumerateArray())
            {
                var id       = t.GetProperty("id").GetInt32();
                var acctEl   = t.TryGetProperty("analytic_account_id", out var a)  && a.ValueKind == JsonValueKind.Array  ? a  : default;
                var boi      = acctEl.ValueKind  == JsonValueKind.Array  ? (acctEl[1].GetString()  ?? "") : "";
                var barcode  = t.TryGetProperty("barcode",          out var bc) && bc.ValueKind == JsonValueKind.String ? bc.GetString() ?? "" : "";
                var ptEl     = t.TryGetProperty("main_part_type_id", out var pt) && pt.ValueKind == JsonValueKind.Array  ? pt : default;
                var partType = ptEl.ValueKind == JsonValueKind.Array ? (ptEl[1].GetString() ?? "") : "";
                result[id]   = (boi, barcode, partType);
            }
            return result;
        }
    }
}
