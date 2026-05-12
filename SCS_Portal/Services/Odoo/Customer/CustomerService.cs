using System.Text.Json;

namespace SCS_Portal.Services.Odoo.Customer
{
    public class CustomerService : ICustomerService
    {
        public async Task<Dictionary<int, string>> FetchCustomerGroupsAsync(List<int> partnerIds, OdooRpcClient rpc)
        {
            if (partnerIds.Count == 0) return new Dictionary<int, string>();

            var json = await rpc.SearchReadAsync("res.partner",
                new object?[] { new object?[] { "id", "in", partnerIds } },
                new[] { "customer_group" });

            var result = new Dictionary<int, string>();
            foreach (var p in json.EnumerateArray())
            {
                var id    = p.GetProperty("id").GetInt32();
                var group = "";
                if (p.TryGetProperty("customer_group", out var cg))
                {
                    if (cg.ValueKind == JsonValueKind.Array)
                        group = cg[1].GetString() ?? "";
                    else if (cg.ValueKind == JsonValueKind.String)
                        group = cg.GetString() ?? "";
                }
                result[id] = group;
            }
            return result;
        }
    }
}
