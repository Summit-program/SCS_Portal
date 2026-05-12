using System.Text.Json;

namespace SCS_Portal.Services.Odoo.Product
{
    public class ProductService : IProductService
    {
        public async Task<Dictionary<int, string>> FetchDefaultCodesAsync(List<int> productIds, OdooRpcClient rpc)
        {
            if (productIds.Count == 0) return new Dictionary<int, string>();

            var json = await rpc.SearchReadAsync("product.product",
                new object?[] { new object?[] { "id", "in", productIds } },
                new[] { "default_code" });

            var result = new Dictionary<int, string>();
            foreach (var p in json.EnumerateArray())
            {
                var id   = p.GetProperty("id").GetInt32();
                var code = p.TryGetProperty("default_code", out var dc) && dc.ValueKind == JsonValueKind.String ? dc.GetString() ?? "" : "";
                result[id] = code;
            }
            return result;
        }
    }
}
